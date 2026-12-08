using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;

namespace CrateSync.Platform.Tenancy.Application.Tenants.UpdateCompanySettings;

public sealed record UpdateCompanySettingsCommand(
    Guid TenantId,
    string? LegalName,
    string? RegistrationNumber,
    string? TaxNumber,
    string? BillingAddress,
    string? Email,
    string? Phone,
    string? LogoUrl,
    string? BrandColour) : ICommand<Result>;
