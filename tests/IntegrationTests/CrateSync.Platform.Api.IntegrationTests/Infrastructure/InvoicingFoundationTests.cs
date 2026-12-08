using CrateSync.Platform.Invoicing.Domain.Invoices;
using CrateSync.Platform.Invoicing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class InvoicingFoundationTests
{
    [Fact]
    public void Issued_document_has_no_payment_settlement_and_preserves_line_values()
    {
        var line = new InvoiceLineData(Guid.NewGuid(), Guid.NewGuid(), 4, 10m, 20m);
        var invoice = CustomerInvoice.Issue(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "INV-1", "zar", DateTimeOffset.UtcNow, null, [line], "{}");

        invoice.Status.ShouldBe(CommercialInvoiceStatus.Issued);
        invoice.Currency.ShouldBe("ZAR");
        invoice.TotalAmount.ShouldBe(80m);
        invoice.Lines.Single().Id.ShouldBe(line.Id);
        invoice.DocumentSnapshotJson.ShouldBe("{}");
    }

    [Fact]
    public void Restore_preserves_legacy_identifiers_and_void_status()
    {
        var id = InvoiceId.New();
        var line = new InvoiceLineData(Guid.NewGuid(), Guid.NewGuid(), 1, 1m, 5m);
        var now = DateTimeOffset.UtcNow;
        var invoice = CustomerInvoice.RestoreIssued(id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "INV-OLD", "ZAR", now, null, [line], null, now);

        invoice.Id.ShouldBe(id);
        invoice.Lines.Single().Id.ShouldBe(line.Id);
        invoice.Status.ShouldBe(CommercialInvoiceStatus.Void);
        invoice.DocumentSnapshotJson.ShouldBeNull();
    }

    [Fact]
    public void Empty_invoice_is_rejected()
    {
        Should.Throw<InvalidOperationException>(() => CustomerInvoice.Issue(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "INV-1", "ZAR",
            DateTimeOffset.UtcNow, null, [], "{}"));
    }

    [Fact]
    public void Invoicing_model_has_independent_schema_and_unique_order_index()
    {
        var options = new DbContextOptionsBuilder<InvoicingDbContext>()
            .UseSqlServer("Server=localhost;Database=CrateSyncModelTests;Integrated Security=True")
            .Options;
        using var context = new InvoicingDbContext(options);

        context.Model.GetEntityTypes().All(entity => entity.GetSchema() == "invoicing").ShouldBeTrue();
        var invoice = context.Model.FindEntityType(typeof(CustomerInvoice))!;
        invoice.GetIndexes().Any(index => index.IsUnique && index.Properties
            .Select(property => property.Name).SequenceEqual(new[] { "TenantId", "SalesOrderId" }))
            .ShouldBeTrue();
        invoice.FindProperty("AmountPaid").ShouldBeNull();
        invoice.FindProperty("OutstandingAmount").ShouldBeNull();
    }
}
