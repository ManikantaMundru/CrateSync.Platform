using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class InvoiceDocumentSnapshotTests
{
    [Fact]
    public void Captured_Snapshot_Cannot_Be_Replaced()
    {
        var now = DateTimeOffset.UtcNow;
        var invoice = CustomerInvoice.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "INV-1", new Currency("ZAR"),
            new[] { new CustomerInvoiceLineSnapshot(Guid.NewGuid(), 2, 5, 100, "ZAR") },
            now, now);

        invoice.CaptureDocumentSnapshot("{\"version\":1}");
        Should.Throw<InvalidOperationException>(() => invoice.CaptureDocumentSnapshot("{}"));
        invoice.DocumentSnapshotJson.ShouldBe("{\"version\":1}");
        invoice.TotalAmount.ShouldBe(200m);
    }

    [Fact]
    public void Model_Should_Map_Nullable_Snapshot_For_Legacy_Invoices()
    {
        var options = new DbContextOptionsBuilder<FinanceDbContext>()
            .UseSqlServer("Server=localhost;Database=CrateSyncModelTests;Integrated Security=True;TrustServerCertificate=True")
            .Options;
        using var context = new FinanceDbContext(options);
        var property = context.Model.FindEntityType(typeof(CustomerInvoice))!
            .FindProperty(nameof(CustomerInvoice.DocumentSnapshotJson))!;
        property.IsNullable.ShouldBeTrue();
        property.GetColumnType().ShouldBe("nvarchar(max)");
    }
}
