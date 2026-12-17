using System.Text.Json;
using CrateSync.Platform.BuildingBlocks.Application.Events;
using CrateSync.Platform.IntegrationContracts.Sales;
using CrateSync.Platform.Invoicing.Contracts;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class InvoiceOutboxReplayTests
{
    [Fact]
    public async Task Replay_after_commercial_commit_registers_original_invoice_once()
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.ResetAsync();
        var token = TestContext.Current.CancellationToken;
        var notification = CreateEvent(factory.TenantId);
        var line = notification.Lines.Single();

        // Simulate the durable state after Invoicing commits but before Finance
        // registers the receivable or Sales acknowledges the outbox message.
        IssuedInvoice original;
        await using (var scope = factory.Services.CreateAsyncScope())
        {
            var issuance = scope.ServiceProvider.GetRequiredService<IInvoiceIssuanceService>();
            original = await issuance.IssueAsync(new IssueInvoiceRequest(
                notification.TenantId, notification.CustomerId, notification.SalesOrderId,
                line.Currency, notification.OccurredAtUtc, notification.OccurredAtUtc.AddDays(30),
                true, "INV", "Simple", "{}",
                [new IssueInvoiceLine(line.ProductVarietyId, line.Quantity, line.PackSize, line.UnitPrice)]),
                token);
        }

        await using var connection = new SqlConnection(factory.ConnectionString);
        await connection.OpenAsync(token);

        (await ReadInvoicesAsync(connection, "finance", notification, token)).ShouldBeEmpty();
        await InsertEventAsync(connection, notification, token);

        (await DispatchAsync(factory, token)).ShouldBeTrue();
        await AssertRegisteredAsync(connection, notification, original, token);
        (await ReadStateAsync(connection, notification.Id, token)).Attempts.ShouldBe(1);

        // A second delivery of the same durable event must reuse both records.
        // This is test-only fault-state setup, not a production replay endpoint.
        await connection.ExecuteAsync(new CommandDefinition("""
            UPDATE sales.OutboxMessages
            SET ProcessedAtUtc = NULL, NextAttemptAtUtc = @Now
            WHERE Id = @Id;
            """, new { notification.Id, Now = DateTimeOffset.UtcNow.AddMinutes(-1) },
            cancellationToken: token));

        (await DispatchAsync(factory, token)).ShouldBeTrue();
        await AssertRegisteredAsync(connection, notification, original, token);
        var state = await ReadStateAsync(connection, notification.Id, token);
        state.Attempts.ShouldBe(2);
        state.ProcessedAtUtc.ShouldNotBeNull();
        state.LastError.ShouldBeNull();
        (await DispatchAsync(factory, token)).ShouldBeFalse();

        var sequence = await connection.QuerySingleAsync<long>(new CommandDefinition("""
            SELECT LastNumber FROM invoicing.InvoiceSequences WHERE TenantId = @TenantId;
            """, new { notification.TenantId }, cancellationToken: token));
        sequence.ShouldBe(1L);
    }

    [Fact]
    public async Task Invalid_event_is_not_acknowledged_and_remains_available_for_retry()
    {
        using var factory = new CustomWebApplicationFactory();
        await factory.ResetAsync();
        var token = TestContext.Current.CancellationToken;
        var notification = new SalesOrderFulfilledIntegrationEvent(
            factory.TenantId, Guid.NewGuid(), Guid.NewGuid(), "SO-INVALID",
            [], DateTimeOffset.UtcNow);

        await using var connection = new SqlConnection(factory.ConnectionString);
        await connection.OpenAsync(token);
        await InsertEventAsync(connection, notification, token);

        (await DispatchAsync(factory, token)).ShouldBeTrue();
        var state = await ReadStateAsync(connection, notification.Id, token);
        state.Attempts.ShouldBe(1);
        state.ProcessedAtUtc.ShouldBeNull();
        state.LastError.ShouldBe("InvalidOperationException");
        state.NextAttemptAtUtc.ShouldBeGreaterThan(notification.OccurredAtUtc);
        (await ReadInvoicesAsync(connection, "invoicing", notification, token)).ShouldBeEmpty();
        (await ReadInvoicesAsync(connection, "finance", notification, token)).ShouldBeEmpty();
    }

    private static SalesOrderFulfilledIntegrationEvent CreateEvent(Guid tenantId) =>
        new(tenantId, Guid.NewGuid(), Guid.NewGuid(), "SO-REPLAY",
            [new SalesOrderFulfilledLineIntegrationContract(
                Guid.NewGuid(), Guid.NewGuid(), 5, 10m, 20m, "ZAR")],
            DateTimeOffset.UtcNow);

    private static async Task<bool> DispatchAsync(
        CustomWebApplicationFactory factory, CancellationToken token)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IOutboxDispatcher>()
            .DispatchNextAsync(token);
    }

    private static Task InsertEventAsync(
        SqlConnection connection,
        SalesOrderFulfilledIntegrationEvent notification,
        CancellationToken token) =>
        connection.ExecuteAsync(new CommandDefinition("""
            INSERT INTO sales.OutboxMessages
                (Id, TenantId, EventType, Payload, OccurredAtUtc, NextAttemptAtUtc, Attempts)
            VALUES (@Id, @TenantId, 'sales.order-fulfilled.v1', @Payload, @OccurredAtUtc, @Due, 0);
            """, new
            {
                notification.Id,
                notification.TenantId,
                notification.OccurredAtUtc,
                Payload = JsonSerializer.Serialize(notification),
                Due = DateTimeOffset.UtcNow.AddMinutes(-1)
            }, cancellationToken: token));

    private static async Task<InvoiceRow[]> ReadInvoicesAsync(
        SqlConnection connection, string schema,
        SalesOrderFulfilledIntegrationEvent notification, CancellationToken token)
    {
        // Only fixed, test-owned schema names are permitted.
        var table = schema switch
        {
            "finance" => "finance.CustomerInvoices",
            "invoicing" => "invoicing.CustomerInvoices",
            _ => throw new ArgumentOutOfRangeException(nameof(schema))
        };
        return (await connection.QueryAsync<InvoiceRow>(new CommandDefinition(
            $"SELECT Id, InvoiceNumber FROM {table} WHERE TenantId = @TenantId AND SalesOrderId = @SalesOrderId;",
            new { notification.TenantId, notification.SalesOrderId },
            cancellationToken: token))).ToArray();
    }

    private static async Task AssertRegisteredAsync(
        SqlConnection connection, SalesOrderFulfilledIntegrationEvent notification,
        IssuedInvoice original, CancellationToken token)
    {
        foreach (var schema in new[] { "finance", "invoicing" })
        {
            var rows = await ReadInvoicesAsync(connection, schema, notification, token);
            rows.Length.ShouldBe(1);
            rows[0].Id.ShouldBe(original.Id);
            rows[0].InvoiceNumber.ShouldBe(original.InvoiceNumber);
        }

        var state = await ReadStateAsync(connection, notification.Id, token);
        state.ProcessedAtUtc.ShouldNotBeNull();
        state.LastError.ShouldBeNull();
    }

    private static Task<OutboxState> ReadStateAsync(
        SqlConnection connection, Guid id, CancellationToken token) =>
        connection.QuerySingleAsync<OutboxState>(new CommandDefinition("""
            SELECT Attempts, ProcessedAtUtc, NextAttemptAtUtc, LastError
            FROM sales.OutboxMessages WHERE Id = @Id;
            """, new { Id = id }, cancellationToken: token));

    private sealed record InvoiceRow(Guid Id, string InvoiceNumber);
    private sealed record OutboxState(
        int Attempts, DateTimeOffset? ProcessedAtUtc, DateTimeOffset NextAttemptAtUtc, string? LastError);
}
