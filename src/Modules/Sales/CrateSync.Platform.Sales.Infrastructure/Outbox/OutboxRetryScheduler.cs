using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Sales.Application.Outbox.RetryOutboxMessage;
using Dapper;

namespace CrateSync.Platform.Sales.Infrastructure.Outbox;

internal sealed class OutboxRetryScheduler(
    ISqlConnectionFactory connectionFactory,
    TimeProvider clock) : IOutboxRetryScheduler
{
    public async Task<RetryOutboxMessageResult> ScheduleAsync(
        RetryOutboxMessageCommand command,
        CancellationToken cancellationToken)
    {
        if (command.TenantId == Guid.Empty || command.MessageId == Guid.Empty ||
            command.ExpectedAttempts < 1)
        {
            return RetryOutboxMessageResult.NotEligible;
        }

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        if (!await SalesOutboxLock.TryAcquireAsync(connection, transaction, cancellationToken))
            return RetryOutboxMessageResult.Busy;

        var now = clock.GetUtcNow();

        var changed = await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE sales.OutboxMessages
            SET NextAttemptAtUtc = @Now
            WHERE Id = @MessageId AND TenantId = @TenantId
                AND ProcessedAtUtc IS NULL
                AND Attempts = @ExpectedAttempts
                AND LastError IS NOT NULL
                AND NextAttemptAtUtc > @Now;
            """, new
            {
                command.MessageId,
                command.TenantId,
                command.ExpectedAttempts,
                Now = now
            }, transaction, cancellationToken: cancellationToken));

        if (changed == 1)
        {
            await transaction.CommitAsync(cancellationToken);
            return RetryOutboxMessageResult.Scheduled;
        }

        var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT CASE WHEN EXISTS (
                SELECT 1 FROM sales.OutboxMessages
                WHERE Id = @MessageId AND TenantId = @TenantId
            ) THEN 1 ELSE 0 END;
            """, new { command.MessageId, command.TenantId },
            transaction, cancellationToken: cancellationToken));

        return exists == 1
            ? RetryOutboxMessageResult.NotEligible
            : RetryOutboxMessageResult.NotFound;
    }
}
