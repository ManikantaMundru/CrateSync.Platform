namespace CrateSync.Platform.Api.Requests.InboundShipments;

public sealed record CreateInboundShipmentRequest(
    Guid SupplierId,
    string TrackingNumber,
    string OriginCountry,
    DateTimeOffset ExpectedArrivalAtUtc,
    IReadOnlyList<AddShipmentLineRequest>? Lines = null,
    CreateShipmentFreightRequest? Freight = null);

public sealed record CreateShipmentFreightRequest(
    string? ContainerNumber = null,
    string? BillOfLadingNumber = null,
    string? PortOfLoading = null,
    string? PortOfDischarge = null,
    string? VesselName = null,
    string? VoyageNumber = null);
