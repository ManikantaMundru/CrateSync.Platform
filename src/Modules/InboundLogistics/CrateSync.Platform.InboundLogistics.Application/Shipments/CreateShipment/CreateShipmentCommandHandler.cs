using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.InboundLogistics.Application.Abstractions;
using CrateSync.Platform.InboundLogistics.Application.Shipments.Common;
using CrateSync.Platform.InboundLogistics.Domain.Shipments;
using CrateSync.Platform.InboundLogistics.Domain.ValueObjects;

namespace CrateSync.Platform.InboundLogistics.Application.Shipments.CreateShipment;

internal sealed class CreateShipmentCommandHandler(
    IInboundShipmentRepository repository,
    IInboundLogisticsUnitOfWork unitOfWork,
    ITenantContext tenantContext,
    TimeProvider timeProvider) :
    ICommandHandler<CreateShipmentCommand, Result<Guid>>
{
    private readonly IInboundShipmentRepository _repository = repository;
    private readonly IInboundLogisticsUnitOfWork _unitOfWork = unitOfWork;
    private readonly ITenantContext _tenantContext = tenantContext;
    private readonly TimeProvider _timeProvider = timeProvider;

    public async Task<Result<Guid>> Handle(
        CreateShipmentCommand request,
        CancellationToken cancellationToken)
    {
        var tenantId = _tenantContext.TenantId;
        var trackingNumber = request.TrackingNumber.Trim();

        if (await _repository.TrackingNumberExistsAsync(
                tenantId,
                trackingNumber,
                cancellationToken))
        {
            return Result<Guid>.Failure(
                ShipmentErrors.TrackingNumberAlreadyExists(trackingNumber));
        }

        var now = _timeProvider.GetUtcNow();
        var shipment = InboundShipment.Create(
            tenantId,
            request.SupplierId,
            new TrackingNumber(trackingNumber),
            new CountryCode(request.OriginCountry),
            request.ExpectedArrivalAtUtc,
            now);

        if (request.Lines is not null)
        {
            foreach (var line in request.Lines)
            {
                var batchCode = new BatchCode(line.BatchCode);

                if (shipment.HasBatchForVariety(line.ProductVarietyId, batchCode))
                    return Result<Guid>.Failure(ShipmentErrors.Conflict(
                        "InboundLogistics.Shipment.DuplicateBatchForVariety",
                        $"Batch code '{batchCode}' already exists for this product variety on the shipment."));

                shipment.AddLine(
                    line.ProductId,
                    line.ProductVarietyId,
                    batchCode,
                    new CrateQuantity(line.ExpectedQuantity),
                    line.FruitsPerPack is int count
                        ? PackSize.ByCount(count)
                        : new PackSize(line.PackSizeKg!.Value),
                    line.UnitCost.HasValue && line.Currency is not null
                        ? new Money(line.UnitCost.Value, new Currency(line.Currency))
                        : null,
                    now);
            }
        }

        if (request.Freight is { } freight)
        {
            shipment.UpdateShippingAndCustomsReferences(
                freight.ContainerNumber,
                freight.BillOfLadingNumber,
                freight.PortOfLoading,
                freight.PortOfDischarge,
                freight.VesselName,
                freight.VoyageNumber,
                null,
                null,
                null,
                null,
                now);
        }

        // Track the complete aggregate only after every line and reference
        // is accepted. EF persists the header and child rows in one transaction.
        _repository.Add(shipment);

        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return Result<Guid>.Success(shipment.Id.Value);
    }
}
