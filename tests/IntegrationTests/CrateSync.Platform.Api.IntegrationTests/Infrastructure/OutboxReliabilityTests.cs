using System.Net;
using System.Net.Http.Json;
using CrateSync.Platform.BuildingBlocks.Application.Events;
using CrateSync.Platform.Sales.Application.Outbox.RetryOutboxMessage;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class OutboxReliabilityTests
{
    [Fact]
    public async Task Retention_deletes_only_old_successful_events_in_bounded_batches()
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.ResetAsync();
        var token = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(factory.ConnectionString);
        await connection.OpenAsync(token);

        var now = DateTimeOffset.UtcNow;
        var oldest = await InsertAsync(connection, factory.TenantId, now.AddDays(-120), now.AddDays(-119), 1, null, token);
        var old = await InsertAsync(connection, factory.TenantId, now.AddDays(-110), now.AddDays(-109), 1, null, token);
        var recent = await InsertAsync(connection, factory.TenantId, now.AddDays(-2), now.AddDays(-1), 1, null, token);
        var pending = await InsertAsync(connection, factory.TenantId, now.AddDays(-120), null, 0, null, token);
        var failed = await InsertAsync(connection, factory.TenantId, now.AddDays(-120), null, 5, "TimeoutException", token);
        var inconsistent = await InsertAsync(connection, factory.TenantId, now.AddDays(-120), now.AddDays(-119), 5, "TimeoutException", token);

        await using var scope = factory.Services.CreateAsyncScope();
        var retention = scope.ServiceProvider.GetRequiredService<IOutboxRetention>();

        (await retention.DeleteProcessedBatchAsync(now.AddDays(-90), 1, token)).ShouldBe(1);
        var ids = await ReadIdsAsync(connection, token);
        ids.ShouldNotContain(oldest);
        ids.ShouldContain(old);

        (await retention.DeleteProcessedBatchAsync(now.AddDays(-90), 10, token)).ShouldBe(1);
        ids = await ReadIdsAsync(connection, token);
        ids.Length.ShouldBe(4);
        ids.ShouldContain(recent);
        ids.ShouldContain(pending);
        ids.ShouldContain(failed);
        ids.ShouldContain(inconsistent);
    }

    [Fact]
    public async Task Retry_preserves_history_and_rejects_stale_or_wrong_tenant_requests()
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.ResetAsync();
        var token = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(factory.ConnectionString);
        await connection.OpenAsync(token);

        var now = DateTimeOffset.UtcNow;
        var id = await InsertAsync(connection, factory.TenantId, now, null, 3, "TimeoutException", token);
        await using var scope = factory.Services.CreateAsyncScope();
        var scheduler = scope.ServiceProvider.GetRequiredService<IOutboxRetryScheduler>();

        (await scheduler.ScheduleAsync(new(Guid.NewGuid(), id, 3), token))
            .ShouldBe(RetryOutboxMessageResult.NotFound);
        (await scheduler.ScheduleAsync(new(factory.TenantId, id, 2), token))
            .ShouldBe(RetryOutboxMessageResult.NotEligible);
        (await scheduler.ScheduleAsync(new(factory.TenantId, id, 3), token))
            .ShouldBe(RetryOutboxMessageResult.Scheduled);
        (await scheduler.ScheduleAsync(new(factory.TenantId, id, 3), token))
            .ShouldBe(RetryOutboxMessageResult.NotEligible);

        var row = await connection.QuerySingleAsync<RetryState>(new CommandDefinition("""
            SELECT Attempts, LastError, NextAttemptAtUtc, ProcessedAtUtc
            FROM sales.OutboxMessages WHERE Id = @Id;
            """, new { Id = id }, cancellationToken: token));

        row.Attempts.ShouldBe(3);
        row.LastError.ShouldBe("TimeoutException");
        row.ProcessedAtUtc.ShouldBeNull();
        row.NextAttemptAtUtc.ShouldBeLessThanOrEqualTo(DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task Shared_lock_prevents_dispatch_retry_and_cleanup_while_held()
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.ResetAsync();
        var token = TestContext.Current.CancellationToken;
        await using var connection = new SqlConnection(factory.ConnectionString);
        await connection.OpenAsync(token);

        var now = DateTimeOffset.UtcNow;
        var id = await InsertAsync(connection, factory.TenantId, now, null, 3, "TimeoutException", token);
        var old = await InsertAsync(connection, factory.TenantId, now.AddDays(-120), now.AddDays(-119), 1, null, token);

        await using var transaction = await connection.BeginTransactionAsync(token);
        var acquired = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock
                @Resource = 'CrateSync:Sales:Outbox',
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 0;
            SELECT @result;
            """, transaction: transaction, cancellationToken: token));
        acquired.ShouldBeGreaterThanOrEqualTo(0);

        await using var scope = factory.Services.CreateAsyncScope();
        var scheduler = scope.ServiceProvider.GetRequiredService<IOutboxRetryScheduler>();
        var retention = scope.ServiceProvider.GetRequiredService<IOutboxRetention>();
        var dispatcher = scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>();

        (await scheduler.ScheduleAsync(new(factory.TenantId, id, 3), token))
            .ShouldBe(RetryOutboxMessageResult.Busy);
        (await retention.DeleteProcessedBatchAsync(now.AddDays(-90), 10, token)).ShouldBe(0);
        (await dispatcher.DispatchNextAsync(token)).ShouldBeFalse();

        await transaction.RollbackAsync(token);
        (await ReadIdsAsync(connection, token)).ShouldContain(old);
        (await scheduler.ScheduleAsync(new(factory.TenantId, id, 3), token))
            .ShouldBe(RetryOutboxMessageResult.Scheduled);
    }

    [Fact]
    public async Task Tenant_admin_cannot_monitor_or_retry_platform_events()
    {
        using var factory = new CustomWebApplicationFactory();
        using var client = factory.CreateClient();
        var token = TestContext.Current.CancellationToken;

        using var read = await client.GetAsync("/api/platform/outbox", token);
        read.StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        using var retry = await client.PostAsJsonAsync(
            $"/api/platform/outbox/{Guid.NewGuid()}/retry",
            new { tenantId = factory.TenantId, expectedAttempts = 1 }, token);
        retry.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private static async Task<Guid> InsertAsync(
        SqlConnection connection,
        Guid tenantId,
        DateTimeOffset occurred,
        DateTimeOffset? processed,
        int attempts,
        string? error,
        CancellationToken token)
    {
        var id = Guid.NewGuid();
        await connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO sales.OutboxMessages
                (Id, TenantId, EventType, Payload, OccurredAtUtc, NextAttemptAtUtc,
                 ProcessedAtUtc, Attempts, LastError)
            VALUES
                (@Id, @TenantId, 'sales.order-fulfilled.v1', '{}', @Occurred,
                 @NextAttempt, @Processed, @Attempts, @Error);
            """, new
            {
                Id = id,
                TenantId = tenantId,
                Occurred = occurred,
                NextAttempt = DateTimeOffset.UtcNow.AddHours(1),
                Processed = processed,
                Attempts = attempts,
                Error = error
            }, cancellationToken: token));
        return id;
    }

    private static async Task<Guid[]> ReadIdsAsync(SqlConnection connection, CancellationToken token) =>
        (await connection.QueryAsync<Guid>(new CommandDefinition(
            "SELECT Id FROM sales.OutboxMessages;", cancellationToken: token))).ToArray();

    private sealed record RetryState(
        int Attempts, string? LastError, DateTimeOffset NextAttemptAtUtc, DateTimeOffset? ProcessedAtUtc);
}
