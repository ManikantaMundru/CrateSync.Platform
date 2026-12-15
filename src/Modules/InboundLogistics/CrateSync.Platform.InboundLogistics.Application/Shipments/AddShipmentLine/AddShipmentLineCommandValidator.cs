using CrateSync.Platform.InboundLogistics.Application.Shipments.Common;
using FluentValidation;

namespace CrateSync.Platform.InboundLogistics.Application.Shipments.AddShipmentLine;

internal sealed class AddShipmentLineCommandValidator : AbstractValidator<AddShipmentLineCommand>
{
    public AddShipmentLineCommandValidator()
    {
        RuleFor(x => x.ShipmentId).NotEmpty();
        Include(new ShipmentLineDetailsValidator<AddShipmentLineCommand>());
    }
}
