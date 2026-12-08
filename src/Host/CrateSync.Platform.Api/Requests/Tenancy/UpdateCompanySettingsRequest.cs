namespace CrateSync.Platform.Api.Requests.Tenancy;

public sealed record UpdateCompanySettingsRequest(
    string? LegalName,
    string? RegistrationNumber,
    string? TaxNumber,
    string? BillingAddress,
    string? Email,
    string? Phone,
    string? LogoUrl,
    string? BrandColour);
