using System.Text.Json;
using CrateSync.Platform.IntegrationContracts.Sales;
using CrateSync.Platform.Sales.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class SalesOutboxTests
{
    [Fact]
    public void Fulfilment_event_round_trip_preserves_message_identity_and_lines()
    {
        var original = new SalesOrderFulfilledIntegrationEvent(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "SO-1",
            [new SalesOrderFulfilledLineIntegrationContract(
                Guid.NewGuid(), Guid.NewGuid(), 5, 10m, 20m, "ZAR")],
            DateTimeOffset.UtcNow);

        var restored = JsonSerializer.Deserialize<SalesOrderFulfilledIntegrationEvent>(
            JsonSerializer.Serialize(original));

        restored.ShouldNotBeNull();
        restored.Id.ShouldBe(original.Id);
        restored.TenantId.ShouldBe(original.TenantId);
        restored.SalesOrderId.ShouldBe(original.SalesOrderId);
        restored.OccurredAtUtc.ShouldBe(original.OccurredAtUtc);
        restored.Lines.Single().ShouldBe(original.Lines.Single());
    }

    [Fact]
    public void Sales_model_contains_outbox_and_pending_message_index()
    {
        var options = new DbContextOptionsBuilder<SalesDbContext>()
            .UseSqlServer("Server=localhost;Database=CrateSyncModelTests;Integrated Security=True")
            .Options;
        using var context = new SalesDbContext(options);
        var entity = context.Model.GetEntityTypes().Single(type => type.GetTableName() == "OutboxMessages");

        entity.GetSchema().ShouldBe("sales");
        entity.FindPrimaryKey()!.Properties.Single().Name.ShouldBe("Id");
        entity.GetIndexes().Any(index => index.Properties.Select(property => property.Name)
            .SequenceEqual(new[] { "ProcessedAtUtc", "NextAttemptAtUtc", "OccurredAtUtc" }))
            .ShouldBeTrue();
    }
}
