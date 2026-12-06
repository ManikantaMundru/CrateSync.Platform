using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.Sales.Application.Abstractions;
using CrateSync.Platform.Sales.Application.Orders.Common;
using CrateSync.Platform.Sales.Domain.Orders;
using CrateSync.Platform.Sales.Domain.ValueObjects;

namespace CrateSync.Platform.Sales.Application.Orders.UpdateOrderLine;

public sealed record ChangeSalesLineQuantityCommand(Guid SalesOrderId, Guid LineId, int Quantity) : ICommand<Result>;

internal sealed class ChangeSalesLineQuantityCommandHandler(ISalesOrderRepository repository, ISalesUnitOfWork unitOfWork, ITenantContext tenantContext, TimeProvider timeProvider) : ICommandHandler<ChangeSalesLineQuantityCommand, Result>
{
    public async Task<Result> Handle(ChangeSalesLineQuantityCommand request, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdAsync(SalesOrderId.From(request.SalesOrderId), tenantContext.TenantId, cancellationToken);
        if (order is null) return Result.Failure(SalesErrors.OrderNotFound);
        if (request.Quantity <= 0) return Result.Failure(SalesErrors.Conflict("Quantity must be positive."));
        try
        {
            order.ChangeLineQuantity(SalesOrderLineId.From(request.LineId), new CrateQuantity(request.Quantity), timeProvider.GetUtcNow());
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (InvalidOperationException ex) { return Result.Failure(SalesErrors.Conflict(ex.Message)); }
    }
}
