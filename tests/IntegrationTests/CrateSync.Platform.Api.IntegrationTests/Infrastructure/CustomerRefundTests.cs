using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class CustomerRefundTests
{
    [Fact]
    public void Credit_on_unpaid_invoice_reduces_outstanding_without_refund_liability()
    {
        var now = DateTimeOffset.UtcNow;
        var invoice = CreateInvoice(now);
        AddCredit(invoice, 20m, now);

        invoice.OutstandingAmount.ShouldBe(80m);
        invoice.RefundLiability.ShouldBe(0m);
        Should.Throw<InvalidOperationException>(() =>
            invoice.RecordRefund(1m, "REF-1", "Cash", null, Guid.NewGuid(), now, now));
    }

    [Fact]
    public void Partial_and_full_refunds_preserve_gross_payments_and_original_invoice()
    {
        var now = DateTimeOffset.UtcNow;
        var invoice = CreateInvoice(now);
        invoice.RecordPayment(100m, "PAY-1", now, "Cash");
        AddCredit(invoice, 20m, now);

        invoice.RefundLiability.ShouldBe(20m);
        invoice.RecordRefund(5m, "REF-1", "Cash", null, Guid.NewGuid(), now, now);
        invoice.RefundLiability.ShouldBe(15m);
        Should.Throw<InvalidOperationException>(() =>
            invoice.RecordRefund(1m, "ref-1", "Cash", null, Guid.NewGuid(), now, now));
        Should.Throw<InvalidOperationException>(() =>
            invoice.RecordRefund(16m, "REF-2", "Cash", null, Guid.NewGuid(), now, now));

        invoice.RecordRefund(15m, "REF-2", "BankTransfer", null, Guid.NewGuid(), now, now);
        invoice.AmountPaid.ShouldBe(100m);
        invoice.AmountRefunded.ShouldBe(20m);
        invoice.NetCollected.ShouldBe(80m);
        invoice.TotalAmount.ShouldBe(100m);
        invoice.NetAmount.ShouldBe(80m);
        invoice.OutstandingAmount.ShouldBe(0m);
        invoice.RefundLiability.ShouldBe(0m);
        invoice.Status.ShouldBe(InvoiceStatus.Paid);
        invoice.Payments.Count.ShouldBe(1);
        invoice.Refunds.Count.ShouldBe(2);
    }

    [Fact]
    public void Refund_date_cannot_precede_supporting_credit_or_be_in_future()
    {
        var now = DateTimeOffset.UtcNow;
        var invoice = CreateInvoice(now.AddDays(-2));
        invoice.RecordPayment(100m, "PAY-1", now.AddDays(-1), "Cash");
        AddCredit(invoice, 20m, now);

        Should.Throw<InvalidOperationException>(() =>
            invoice.RecordRefund(10m, "REF-1", "Cash", null, Guid.NewGuid(), now.AddSeconds(-1), now));
        Should.Throw<InvalidOperationException>(() =>
            invoice.RecordRefund(10m, "REF-1", "Cash", null, Guid.NewGuid(), now.AddSeconds(1), now));
    }

    [Fact]
    public void Refund_mapping_has_unique_invoice_reference_and_restricts_delete()
    {
        var options = new DbContextOptionsBuilder<FinanceDbContext>()
            .UseSqlServer("Server=localhost;Database=CrateSyncModelTests;Integrated Security=True")
            .Options;
        using var context = new FinanceDbContext(options);
        var entity = context.Model.FindEntityType(typeof(CustomerRefund))!;
        entity.GetTableName().ShouldBe("CustomerRefunds");
        entity.GetForeignKeys().Single().DeleteBehavior.ShouldBe(DeleteBehavior.Restrict);
        entity.GetIndexes().Any(index => index.IsUnique && index.Properties
            .Select(property => property.Name).SequenceEqual(new[] { "CustomerInvoiceId", "Reference" }))
            .ShouldBeTrue();
    }

    private static CustomerInvoice CreateInvoice(DateTimeOffset now) =>
        CustomerInvoice.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "INV-1",
            new Currency("ZAR"), [new CustomerInvoiceLineSnapshot(Guid.NewGuid(), 2, 5m, 50m, "ZAR")],
            now, now);

    private static void AddCredit(CustomerInvoice invoice, decimal amount, DateTimeOffset now) =>
        invoice.IssueCreditNote(new CustomerCreditNote(Guid.NewGuid(), 0, amount,
            "Price adjustment", "CN-1", Guid.NewGuid(), now), 2, 100m);
}
