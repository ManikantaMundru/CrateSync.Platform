namespace CrateSync.Platform.Finance.Domain.Settings;

public sealed class FinanceSettings
{
    private FinanceSettings() { }

    public Guid TenantId { get; private set; }
    public int? DefaultPaymentTermsDays { get; private set; }
    public bool SequentialInvoices { get; private set; }
    public bool SequentialCreditNotes { get; private set; }
    public string InvoicePrefix { get; private set; } = "INV";
    public string CreditNotePrefix { get; private set; } = "CN";
    public string NumberFormat { get; private set; } = "Year";
    public decimal? DefaultTaxRate { get; private set; }
    public bool TaxInclusivePricing { get; private set; }
    public string? BankDetails { get; private set; }
    public string? PaymentInstructions { get; private set; }
    public string? InvoiceFooter { get; private set; }
    public DateTimeOffset UpdatedAtUtc { get; private set; }
    public Guid UpdatedBy { get; private set; }
}
