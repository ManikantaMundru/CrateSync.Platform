using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;

namespace CrateSync.Platform.Tenancy.Application.Tenants.UpdateTerminology;

public sealed record UpdateTerminologyCommand(
    Guid TenantId,
    IReadOnlyDictionary<string, string?> Labels) : ICommand<Result>;
