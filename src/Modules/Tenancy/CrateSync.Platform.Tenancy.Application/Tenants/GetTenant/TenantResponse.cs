namespace CrateSync.Platform.Tenancy.Application.Tenants.GetTenant;

public sealed record TenantResponse(
    Guid Id,
    string Name,
    string Status,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset UpdatedAtUtc,
    string? LegalName = null,
    string? RegistrationNumber = null,
    string? TaxNumber = null,
    string? BillingAddress = null,
    string? Email = null,
    string? Phone = null,
    string? LogoUrl = null,
    string? BrandColour = null);
