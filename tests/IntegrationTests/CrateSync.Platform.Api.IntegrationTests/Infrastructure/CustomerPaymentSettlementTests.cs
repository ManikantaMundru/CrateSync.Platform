using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables;
using Shouldly;
using Xunit;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

public sealed class CustomerPaymentSettlementTests
{
    [Theory]
    [InlineData(0, 0, 100, 0, InvoiceStatus.Pending)]
    [InlineData(0, 25, 75, 0, InvoiceStatus.Partial)]
    [InlineData(0, 100, 0, 0, InvoiceStatus.Paid)]
    [InlineData(20, 90, 0, 10, InvoiceStatus.Paid)]
    public void Settlement_preserves_existing_balance_rules(
        int credits, int paid, int outstanding, int refund, InvoiceStatus status)
    {
        var settlement = new ReceivableSettlement(100m, credits, paid);
        settlement.OutstandingAmount.ShouldBe((decimal)outstanding);
        settlement.RefundLiability.ShouldBe((decimal)refund);
        settlement.Status.ShouldBe(status);
    }

    [Fact]
    public void Multiple_collections_use_the_same_invoice_and_prevent_duplicate_references()
    {
        var now = DateTimeOffset.UtcNow;
        var invoice = CreateInvoice(now);

        invoice.RecordPayment(25m, "CASH-1", now, "Cash");
        invoice.OutstandingAmount.ShouldBe(75m);
        invoice.Status.ShouldBe(InvoiceStatus.Partial);

        Should.Throw<InvalidOperationException>(() =>
            invoice.RecordPayment(10m, "cash-1", now, "Cash"));
        Should.Throw<InvalidOperationException>(() =>
            invoice.RecordPayment(76m, "CASH-2", now, "Cash"));

        invoice.RecordPayment(75m, "BANK-1", now, "BankTransfer");
        invoice.Payments.Count.ShouldBe(2);
        invoice.OutstandingAmount.ShouldBe(0m);
        invoice.Status.ShouldBe(InvoiceStatus.Paid);
    }

    [Fact]
    public void Voided_invoice_cannot_accept_payment()
    {
        var now = DateTimeOffset.UtcNow;
        var invoice = CreateInvoice(now);
        invoice.Void(now);

        Should.Throw<InvalidOperationException>(() =>
            invoice.RecordPayment(10m, "CASH-1", now, "Cash"));
        invoice.Payments.ShouldBeEmpty();
    }

    private static CustomerInvoice CreateInvoice(DateTimeOffset now) =>
        CustomerInvoice.Create(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "INV-1", new Currency("ZAR"),
            [new CustomerInvoiceLineSnapshot(Guid.NewGuid(), 2, 5m, 50m, "ZAR")],
            now, now);
}
