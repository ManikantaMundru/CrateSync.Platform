using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;

namespace CrateSync.Platform.Sales.Application.Orders.ConfirmOrder;

public interface ISalesCreditOverrideAuthorization
{
    Task<bool> CanOverrideAsync(Guid actor, CancellationToken ct);
}

public interface ISalesConfirmationService
{
    Task<Result> ConfirmAsync(Guid tenantId, ConfirmSalesOrderCommand command, CancellationToken cancellationToken);
}

internal sealed class ConfirmSalesOrderCommandHandler(
    ISalesConfirmationService confirmation,
    ITenantContext tenantContext)
    : ICommandHandler<ConfirmSalesOrderCommand, Result>
{
    public Task<Result> Handle(ConfirmSalesOrderCommand request, CancellationToken cancellationToken) =>
        confirmation.ConfirmAsync(tenantContext.TenantId, request, cancellationToken);
}
