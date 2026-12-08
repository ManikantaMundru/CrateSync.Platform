namespace CrateSync.Platform.Tenancy.Domain.Tenants;

public sealed class TenantSettings
{
    public string? LegalName { get; private set; }
    public string? RegistrationNumber { get; private set; }
    public string? TaxNumber { get; private set; }
    public string? BillingAddress { get; private set; }
    public string? Email { get; private set; }
    public string? Phone { get; private set; }
    public string? LogoUrl { get; private set; }
    public string? BrandColour { get; private set; }
    public string? BaseCurrency { get; private set; }
    public string? CountryCode { get; private set; }
    public string? Locale { get; private set; }
    public string? TimeZone { get; private set; }
    public string? DateFormat { get; private set; }

    public string? TerminologyJson { get; private set; }

    internal void UpdateTerminology(IReadOnlyDictionary<string, string?> labels)
    {
        ArgumentNullException.ThrowIfNull(labels);
        var normalized = new SortedDictionary<string, string>(StringComparer.Ordinal);

        foreach (var (key, value) in labels)
        {
            if (!TenantTerminology.IsValid(key, value))
                throw new ArgumentException($"Invalid terminology label for '{key}'.");

            if (!string.IsNullOrWhiteSpace(value))
                normalized.Add(key, value.Trim());
        }

        TerminologyJson = normalized.Count == 0
            ? null
            : System.Text.Json.JsonSerializer.Serialize(normalized);
    }

    internal void UpdateCompany(
        string? legalName,
        string? registrationNumber,
        string? taxNumber,
        string? billingAddress,
        string? email,
        string? phone,
        string? logoUrl,
        string? brandColour)
    {
        var normalizedLegalName = NormalizeOptional(legalName, 200);
        var normalizedRegistrationNumber = NormalizeOptional(registrationNumber, 100);
        var normalizedTaxNumber = NormalizeOptional(taxNumber, 100);
        var normalizedBillingAddress = NormalizeOptional(billingAddress, 500);
        var normalizedEmail = NormalizeOptional(email, 254);
        var normalizedPhone = NormalizeOptional(phone, 50);
        var normalizedLogoUrl = NormalizeOptional(logoUrl, 1000);
        var normalizedBrandColour = NormalizeOptional(brandColour, 7);

        LegalName = normalizedLegalName;
        RegistrationNumber = normalizedRegistrationNumber;
        TaxNumber = normalizedTaxNumber;
        BillingAddress = normalizedBillingAddress;
        Email = normalizedEmail;
        Phone = normalizedPhone;
        LogoUrl = normalizedLogoUrl;
        BrandColour = normalizedBrandColour;
    }

    internal void UpdateRegional(
        string? baseCurrency,
        string? countryCode,
        string? locale,
        string? timeZone,
        string? dateFormat)
    {
        var currency = NormalizeOptional(baseCurrency, 3)?.ToUpperInvariant();
        var country = NormalizeOptional(countryCode, 2)?.ToUpperInvariant();
        var normalizedLocale = NormalizeOptional(locale, 35);
        var zone = NormalizeOptional(timeZone, 100);
        var format = NormalizeOptional(dateFormat, 20);

        if (currency is not null && (currency.Length != 3 || !currency.All(char.IsAsciiLetterUpper)))
            throw new ArgumentException("Currency must be a three-letter code.");
        if (country is not null && (country.Length != 2 || !country.All(char.IsAsciiLetterUpper)))
            throw new ArgumentException("Country must be a two-letter code.");
        if (normalizedLocale is not null)
            normalizedLocale = System.Globalization.CultureInfo.GetCultureInfo(normalizedLocale).Name;
        if (zone is not null)
            TimeZoneInfo.FindSystemTimeZoneById(zone);
        if (format is not null && format is not ("dd/MM/yyyy" or "yyyy-MM-dd" or "MM/dd/yyyy" or "yyyy/MM/dd"))
            throw new ArgumentException("Unsupported date format.");

        BaseCurrency = currency;
        CountryCode = country;
        Locale = normalizedLocale;
        TimeZone = zone;
        DateFormat = format;
    }

    private static string? NormalizeOptional(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        value = value.Trim();
        if (value.Length > maxLength)
            throw new ArgumentException($"Value cannot exceed {maxLength} characters.");

        return value;
    }
}
