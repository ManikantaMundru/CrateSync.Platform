using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.InboundLogistics.Application.Shipments.Common;

namespace CrateSync.Platform.InboundLogistics.Application.Shipments.AddShipmentLine;

public sealed record AddShipmentLineCommand(
    Guid ShipmentId,
    Guid ProductId,
    Guid ProductVarietyId,
    string BatchCode,
    int ExpectedQuantity,
    decimal? PackSizeKg,
    decimal? UnitCost = null,
    string? Currency = null,
    int? FruitsPerPack = null) : ICommand<Result<Guid>>, IShipmentLineDetails;
