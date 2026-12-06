using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.Sales.Application.Abstractions;
using CrateSync.Platform.Sales.Application.Orders.Common;
using CrateSync.Platform.Sales.Domain.Orders;
using CrateSync.Platform.Sales.Domain.ValueObjects;

namespace CrateSync.Platform.Sales.Application.Orders.AddOrderLine;

public sealed record FifoSalesLine(Guid BatchId, string BatchCode, int Quantity, decimal PackSize, int? FruitsPerPack, decimal UnitPrice);
public sealed record AddFifoLinesCommand(Guid SalesOrderId, Guid WarehouseId, Guid ProductVarietyId, string OriginCountry, string Currency, IReadOnlyCollection<FifoSalesLine> Lines) : ICommand<Result>;

internal sealed class AddFifoLinesCommandHandler(ISalesOrderRepository repository, ISalesUnitOfWork unitOfWork, ITenantContext tenantContext, TimeProvider timeProvider) : ICommandHandler<AddFifoLinesCommand, Result>
{
    public async Task<Result> Handle(AddFifoLinesCommand request, CancellationToken cancellationToken)
    {
        var order = await repository.GetByIdAsync(SalesOrderId.From(request.SalesOrderId), tenantContext.TenantId, cancellationToken);
        if (order is null || order.WarehouseId != request.WarehouseId) return Result.Failure(SalesErrors.OrderNotFound);
        if (order.Status != SalesOrderStatus.Draft || request.Lines.Count == 0 ||
            request.Lines.Select(x => x.BatchId).Distinct().Count() != request.Lines.Count ||
            request.Lines.Any(x => x.BatchId == Guid.Empty || string.IsNullOrWhiteSpace(x.BatchCode) || x.BatchCode.Length > 100 || x.Quantity <= 0 || x.PackSize <= 0 || x.UnitPrice <= 0 || x.FruitsPerPack is <= 0 ||
                order.Lines.Any(l => l.BatchId == x.BatchId && l.ProductVarietyId == request.ProductVarietyId && l.OriginCountry == request.OriginCountry)))
            return Result.Failure(SalesErrors.Conflict("The order or batch selection has changed. Refresh the allocation."));
        if (order.Lines.Any(l => l.UnitPrice.Currency.Code != request.Currency))
            return Result.Failure(SalesErrors.Conflict("All order lines must use the same currency."));
        try
        {
            // Construct all value objects before changing the aggregate.
            var lines = request.Lines.Select(x => (Line: x, Quantity: new CrateQuantity(x.Quantity), Pack: new PackSize(x.PackSize), Price: new Money(x.UnitPrice, new Currency(request.Currency)))).ToArray();
            var now = timeProvider.GetUtcNow();
            foreach (var x in lines)
                order.AddLine(request.ProductVarietyId, x.Quantity, x.Pack, x.Price, now, request.OriginCountry, x.Line.BatchId, x.Line.BatchCode, x.Line.FruitsPerPack);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            return Result.Success();
        }
        catch (InvalidOperationException ex) { return Result.Failure(SalesErrors.Conflict(ex.Message)); }
        catch (ArgumentException ex) { return Result.Failure(SalesErrors.Conflict(ex.Message)); }
    }
}
