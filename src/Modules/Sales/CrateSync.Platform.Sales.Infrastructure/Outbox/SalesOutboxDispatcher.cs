using System.Text.Json;
using CrateSync.Platform.BuildingBlocks.Application.Events;
using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.IntegrationContracts.Sales;
using Dapper;
using MediatR;

namespace CrateSync.Platform.Sales.Infrastructure.Outbox;

internal sealed class SalesOutboxDispatcher(
    ISqlConnectionFactory connectionFactory,
    IPublisher publisher,
    TimeProvider clock) : IOutboxDispatcher
{
    public async Task<bool> DispatchNextAsync(CancellationToken cancellationToken = default)
    {
        // A transaction-owned application lock serializes this module's dispatcher
        // across API instances. The lock is released automatically on disconnect.
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);

        var lockResult = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock
                @Resource = 'CrateSync:Sales:Outbox',
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 0;
            SELECT @result;
            """, transaction: transaction, cancellationToken: cancellationToken));

        if (lockResult < 0)
            return false;

        var message = await connection.QuerySingleOrDefaultAsync<PendingMessage>(new CommandDefinition("""
            SELECT TOP (1) Id, TenantId, EventType, Payload, Attempts
            FROM sales.OutboxMessages
            WHERE ProcessedAtUtc IS NULL AND NextAttemptAtUtc <= @Now
            ORDER BY NextAttemptAtUtc, OccurredAtUtc, Id;
            """, new { Now = clock.GetUtcNow() }, transaction, cancellationToken: cancellationToken));

        if (message is null)
            return false;

        string? failure = null;
        try
        {
            if (message.EventType != SalesOutboxEvents.OrderFulfilled)
                throw new InvalidOperationException("Unsupported outbox event type.");

            var notification = JsonSerializer.Deserialize<SalesOrderFulfilledIntegrationEvent>(message.Payload)
                ?? throw new InvalidOperationException("Invalid outbox payload.");

            if (notification.Id != message.Id || notification.TenantId != message.TenantId)
                throw new InvalidOperationException("Outbox event identity does not match its envelope.");

            await publisher.Publish(notification, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            // Do not persist exception messages: they can contain sensitive business data.
            failure = exception.GetType().Name;
        }

        var now = clock.GetUtcNow();
        var attempts = message.Attempts == int.MaxValue ? int.MaxValue : message.Attempts + 1;
        var delay = TimeSpan.FromSeconds(Math.Min(900, 5 * Math.Pow(2, Math.Min(attempts - 1, 8))));

        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE sales.OutboxMessages
            SET Attempts = @Attempts,
                ProcessedAtUtc = @ProcessedAtUtc,
                NextAttemptAtUtc = @NextAttemptAtUtc,
                LastError = @LastError
            WHERE Id = @Id AND ProcessedAtUtc IS NULL;
            """, new
            {
                message.Id,
                Attempts = attempts,
                ProcessedAtUtc = failure is null ? (DateTimeOffset?)now : null,
                NextAttemptAtUtc = failure is null ? now : now.Add(delay),
                LastError = failure
            }, transaction, cancellationToken: cancellationToken));

        await transaction.CommitAsync(cancellationToken);
        return true;
    }

    private sealed record PendingMessage(Guid Id, Guid TenantId, string EventType, string Payload, int Attempts);
}
