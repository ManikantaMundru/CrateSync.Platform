namespace CrateSync.Platform.InboundLogistics.Application.Shipments.Common;

public interface IShipmentLineDetails
{
    Guid ProductId { get; }
    Guid ProductVarietyId { get; }
    string BatchCode { get; }
    int ExpectedQuantity { get; }
    decimal? PackSizeKg { get; }
    decimal? UnitCost { get; }
    string? Currency { get; }
    int? FruitsPerPack { get; }
}

public sealed record ShipmentLineInput(
    Guid ProductId,
    Guid ProductVarietyId,
    string BatchCode,
    int ExpectedQuantity,
    decimal? PackSizeKg,
    decimal? UnitCost = null,
    string? Currency = null,
    int? FruitsPerPack = null) : IShipmentLineDetails;
