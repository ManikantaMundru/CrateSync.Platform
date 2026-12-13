using CrateSync.Platform.BuildingBlocks.Application.Events;
using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using Dapper;

namespace CrateSync.Platform.Sales.Infrastructure.Outbox;

internal sealed class SalesOutboxRetention(
    ISqlConnectionFactory connectionFactory,
    TimeProvider clock) : IOutboxRetention
{
    public async Task<int> DeleteProcessedBatchAsync(
        DateTimeOffset cutoffUtc,
        int batchSize,
        CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(batchSize, 1);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(batchSize, 1000);

        if (cutoffUtc > clock.GetUtcNow().AddDays(-7))
            throw new ArgumentOutOfRangeException(nameof(cutoffUtc));

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await SalesOutboxLock.TryAcquireAsync(connection, transaction, cancellationToken))
            return 0;

        var deleted = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            ;WITH Expired AS (
                SELECT TOP (@BatchSize) *
                FROM sales.OutboxMessages
                WHERE ProcessedAtUtc IS NOT NULL
                    AND ProcessedAtUtc < @CutoffUtc
                    AND LastError IS NULL
                ORDER BY ProcessedAtUtc, Id
            )
            DELETE FROM Expired;
            SELECT @@ROWCOUNT;
            """, new { BatchSize = batchSize, CutoffUtc = cutoffUtc },
            transaction, cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return deleted;
    }
}
