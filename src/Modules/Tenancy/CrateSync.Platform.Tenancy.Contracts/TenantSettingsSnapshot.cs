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
    string? DateFormat);
