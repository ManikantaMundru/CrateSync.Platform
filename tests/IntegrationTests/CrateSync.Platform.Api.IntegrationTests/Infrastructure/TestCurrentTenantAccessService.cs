using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Api.Authorization;

namespace CrateSync.Platform.Api.IntegrationTests.Infrastructure;

internal sealed class TestCurrentTenantAccessService
    : ICurrentTenantAccessService
{
    public bool AllowCosts { get; init; } = true;

    public Task<bool> HasPermissionAsync(
        TenantPermission permission,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(permission != TenantPermission.ManageCosts || AllowCosts);

    public Task<bool> HasTenantAccessAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> IsTenantAdminAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> HasTenantWideReadAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> CanReadWarehouseAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> CanOperateWarehouseAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<bool> CanAdminWarehouseAsync(
        Guid warehouseId,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(true);

    public Task<IReadOnlySet<Guid>>
        GetAssignedWarehouseIdsAsync(
            CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlySet<Guid>>(
            new HashSet<Guid>());
}
