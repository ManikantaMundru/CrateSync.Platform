using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;

namespace CrateSync.Platform.Tenancy.Application.Tenants.UpdateRegionalSettings;

public sealed record UpdateRegionalSettingsCommand(
    Guid TenantId,
    string? BaseCurrency,
    string? CountryCode,
    string? Locale,
    string? TimeZone,
    string? DateFormat) : ICommand<Result>;
