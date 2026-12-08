namespace CrateSync.Platform.Tenancy.Contracts;

public sealed record TenantSettingsSnapshot(
    Guid TenantId,
    string? LegalName,
    string? RegistrationNumber,
    string? TaxNumber,
    string? BillingAddress,
    string? Email,
    string? Phone,
    string? LogoUrl,
    string? BrandColour,
    string? BaseCurrency,
    string? CountryCode,
    string? Locale,
    string? TimeZone,
    string? DateFormat,
    string? TerminologyJson = null)
{
    public IReadOnlyDictionary<string, string> GetTerminology()
    {
        if (string.IsNullOrWhiteSpace(TerminologyJson))
            return System.Collections.Immutable.ImmutableDictionary<string, string>.Empty;

        return System.Text.Json.JsonSerializer.Deserialize<
            System.Collections.Immutable.ImmutableDictionary<string, string>>(TerminologyJson)
            ?? System.Collections.Immutable.ImmutableDictionary<string, string>.Empty;
    }
}

