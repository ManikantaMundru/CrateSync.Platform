using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.InboundLogistics.Application.Shipments.Common;

namespace CrateSync.Platform.InboundLogistics.Application.Shipments.CreateShipment;

public sealed record CreateShipmentCommand(
    Guid SupplierId,
    string TrackingNumber,
    string OriginCountry,
    DateTimeOffset ExpectedArrivalAtUtc,
    IReadOnlyList<ShipmentLineInput>? Lines = null,
    ShipmentFreightDetails? Freight = null) : ICommand<Result<Guid>>;

public sealed record ShipmentFreightDetails(
    string? ContainerNumber = null,
    string? BillOfLadingNumber = null,
    string? PortOfLoading = null,
    string? PortOfDischarge = null,
    string? VesselName = null,
    string? VoyageNumber = null);
