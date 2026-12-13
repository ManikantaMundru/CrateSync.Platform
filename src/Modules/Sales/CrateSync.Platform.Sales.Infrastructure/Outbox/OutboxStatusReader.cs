using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Sales.Application.Outbox.GetOutboxStatus;
using Dapper;

namespace CrateSync.Platform.Sales.Infrastructure.Outbox;

internal sealed class OutboxStatusReader(
    ISqlConnectionFactory connectionFactory,
    TimeProvider clock) : IOutboxStatusReader
{
    public async Task<OutboxStatusResponse> GetAsync(
        GetOutboxStatusQuery query,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(query.Page, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(query.Page, 10000);
        ArgumentOutOfRangeException.ThrowIfLessThan(query.PageSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(query.PageSize, 100);

        var now = clock.GetUtcNow();
        const string sql = """
            SELECT
                COUNT_BIG(CASE WHEN ProcessedAtUtc IS NULL THEN 1 END) AS Pending,
                COUNT_BIG(CASE WHEN ProcessedAtUtc IS NULL AND NextAttemptAtUtc <= @Now THEN 1 END) AS Ready,
                COUNT_BIG(CASE WHEN ProcessedAtUtc IS NULL AND Attempts > 0 THEN 1 END) AS Retrying,
                COUNT_BIG(CASE WHEN ProcessedAtUtc IS NOT NULL THEN 1 END) AS Processed,
                MIN(CASE WHEN ProcessedAtUtc IS NULL THEN OccurredAtUtc END) AS OldestPendingAtUtc
            FROM sales.OutboxMessages
            WHERE (@TenantId IS NULL OR TenantId = @TenantId);

            SELECT Id, TenantId, EventType, OccurredAtUtc, NextAttemptAtUtc, Attempts, LastError
            FROM sales.OutboxMessages
            WHERE ProcessedAtUtc IS NULL
                AND (@TenantId IS NULL OR TenantId = @TenantId)
            ORDER BY CASE WHEN Attempts > 0 THEN 0 ELSE 1 END, OccurredAtUtc, Id
            OFFSET @Offset ROWS FETCH NEXT @Limit ROWS ONLY;
            """;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var result = await connection.QueryMultipleAsync(new CommandDefinition(
            sql,
            new
            {
                query.TenantId,
                Now = now,
                Offset = (query.Page - 1) * query.PageSize,
                Limit = query.PageSize + 1
            },
            cancellationToken: cancellationToken));

        var summary = await result.ReadSingleAsync<OutboxSummary>();
        var entries = (await result.ReadAsync<OutboxPendingEntry>()).ToArray();

        return new OutboxStatusResponse(
            now, summary, entries.Take(query.PageSize).ToArray(),
            query.Page, query.PageSize, entries.Length > query.PageSize);
    }
}
