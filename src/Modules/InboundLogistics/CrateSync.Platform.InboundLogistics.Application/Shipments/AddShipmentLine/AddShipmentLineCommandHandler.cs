using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.InboundLogistics.Application.Abstractions;
using CrateSync.Platform.InboundLogistics.Application.Shipments.Common;
using CrateSync.Platform.InboundLogistics.Domain.Shipments;
using CrateSync.Platform.InboundLogistics.Domain.ValueObjects;

namespace CrateSync.Platform.InboundLogistics.Application.Shipments.AddShipmentLine;

internal sealed class AddShipmentLineCommandHandler(
    IInboundShipmentRepository repository,
    IInboundLogisticsUnitOfWork unitOfWork,
    ITenantContext tenantContext,
    TimeProvider timeProvider) :
    ICommandHandler<AddShipmentLineCommand, Result<Guid>>
{
    private readonly IInboundShipmentRepository _repository = repository;
    private readonly IInboundLogisticsUnitOfWork _unitOfWork = unitOfWork;
    private readonly ITenantContext _tenantContext = tenantContext;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<Result<Guid>> Handle(
        AddShipmentLineCommand request,
        CancellationToken cancellationToken)
    {
        var shipment = await _repository.GetByIdAsync(
            InboundShipmentId.From(request.ShipmentId),
            _tenantContext.TenantId,
            cancellationToken);

        if (shipment is null)
            return Result<Guid>.Failure(ShipmentErrors.NotFound(request.ShipmentId));

        if (shipment.Status != ShipmentStatus.Draft)
            return Result<Guid>.Failure(ShipmentErrors.Conflict(
                "InboundLogistics.Shipment.NotDraft",
                "Shipment lines can only be changed while the shipment is in Draft status."));

        var batchCode = new BatchCode(request.BatchCode);

        if (shipment.HasBatchForVariety(request.ProductVarietyId, batchCode))
            return Result<Guid>.Failure(ShipmentErrors.Conflict(
                "InboundLogistics.Shipment.DuplicateBatchForVariety",
                $"Batch code '{batchCode}' already exists for this product variety on the shipment."));

        var lineId = shipment.AddLine(
            request.ProductId,
            request.ProductVarietyId,
            batchCode,
            new CrateQuantity(request.ExpectedQuantity),
            request.FruitsPerPack is int count ? PackSize.ByCount(count) : new PackSize(request.PackSizeKg!.Value),
            request.UnitCost.HasValue && request.Currency is not null
                ? new Money(request.UnitCost.Value, new Currency(request.Currency))
                : null,
            _timeProvider.GetUtcNow());

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(lineId.Value);
    }
}
