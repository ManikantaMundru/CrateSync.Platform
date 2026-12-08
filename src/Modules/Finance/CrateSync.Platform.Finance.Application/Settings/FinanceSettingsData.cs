namespace CrateSync.Platform.Finance.Application.Settings;

public sealed record FinanceSettingsData(
    int? DefaultPaymentTermsDays,
    bool SequentialInvoices,
    bool SequentialCreditNotes,
    string InvoicePrefix,
    string CreditNotePrefix,
    string NumberFormat,
    decimal? DefaultTaxRate,
    bool TaxInclusivePricing,
    string? BankDetails,
    string? PaymentInstructions,
    string? InvoiceFooter)
{
    public static FinanceSettingsData Default { get; } =
        new(null, false, false, "INV", "CN", "Year", null, false, null, null, null);

    public FinanceSettingsData Normalize() => this with
    {
        InvoicePrefix = InvoicePrefix?.Trim().ToUpperInvariant() ?? "",
        CreditNotePrefix = CreditNotePrefix?.Trim().ToUpperInvariant() ?? "",
        BankDetails = Optional(BankDetails),
        PaymentInstructions = Optional(PaymentInstructions),
        InvoiceFooter = Optional(InvoiceFooter)
    };

    public bool IsValid() =>
        (DefaultPaymentTermsDays is null or (>= 0 and <= 365)) &&
        ValidPrefix(InvoicePrefix) && ValidPrefix(CreditNotePrefix) &&
        (NumberFormat is "Simple" or "Year" or "Month") &&
        (DefaultTaxRate is null or (>= 0 and <= 100)) &&
        (!DefaultTaxRate.HasValue || decimal.Round(DefaultTaxRate.Value, 2) == DefaultTaxRate.Value) &&
        (BankDetails?.Length ?? 0) <= 1000 &&
        (PaymentInstructions?.Length ?? 0) <= 1000 &&
        (InvoiceFooter?.Length ?? 0) <= 1000;

    private static bool ValidPrefix(string value) =>
        value is { Length: >= 1 and <= 20 } &&
        value.All(character => char.IsAsciiLetterUpper(character) || char.IsAsciiDigit(character) || character == '-');

    private static string? Optional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

public interface IFinanceSettingsService
{
    Task<FinanceSettingsData> GetAsync(Guid tenantId, CancellationToken cancellationToken = default);
    Task SaveAsync(Guid tenantId, FinanceSettingsData settings, Guid actor, CancellationToken cancellationToken = default);
}
