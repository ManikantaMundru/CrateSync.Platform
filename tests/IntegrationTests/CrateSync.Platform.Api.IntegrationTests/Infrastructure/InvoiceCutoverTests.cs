using CrateSync.Platform.Invoicing.Domain.Numbering;
using CrateSync.Platform.Invoicing.Infrastructure.Persistence;
using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class InvoiceCutoverTests
{
    [Theory]
    [InlineData("Simple", "INV-000123")]
    [InlineData("Year", "INV-2026-000123")]
    [InlineData("Month", "INV-2026-12-000123")]
    public void Invoice_number_format_preserves_existing_convention(string format, string expected)
    {
        InvoiceSequence.Format("INV", format,
            new DateTimeOffset(2026, 12, 8, 0, 0, 0, TimeSpan.Zero), 123)
            .ShouldBe(expected);
    }

    [Fact]
    public void Finance_registration_preserves_commercial_invoice_and_line_ids()
    {
        var id = CustomerInvoiceId.New();
        var lineId = CustomerInvoiceLineId.New();
        var now = DateTimeOffset.UtcNow;

        var invoice = CustomerInvoice.RegisterIssuedDocument(
            id, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "INV-000123",
            new Currency("ZAR"), now, now, now.AddDays(30),
            [(lineId, Guid.NewGuid(), 2, 10m, 50m)], "{}");

        invoice.Id.ShouldBe(id);
        invoice.Lines.Single().Id.ShouldBe(lineId);
        invoice.TotalAmount.ShouldBe(100m);
        invoice.OutstandingAmount.ShouldBe(100m);
        invoice.DocumentSnapshotJson.ShouldBe("{}");

        invoice.RecordPayment(25m, "PAY-1", now);
        invoice.OutstandingAmount.ShouldBe(75m);
    }

    [Fact]
    public void Invoice_sequence_is_owned_by_invoicing_schema()
    {
        var options = new DbContextOptionsBuilder<InvoicingDbContext>()
            .UseSqlServer("Server=localhost;Database=CrateSyncModelTests;Integrated Security=True")
            .Options;
        using var context = new InvoicingDbContext(options);

        var sequence = context.Model.FindEntityType(typeof(InvoiceSequence))!;
        sequence.GetSchema().ShouldBe("invoicing");
        sequence.GetTableName().ShouldBe("InvoiceSequences");
        sequence.FindPrimaryKey()!.Properties.Single().Name.ShouldBe("TenantId");
    }
}
