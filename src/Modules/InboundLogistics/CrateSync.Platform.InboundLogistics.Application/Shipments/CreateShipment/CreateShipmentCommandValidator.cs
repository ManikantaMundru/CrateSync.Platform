using CrateSync.Platform.InboundLogistics.Application.Shipments.Common;
using FluentValidation;

namespace CrateSync.Platform.InboundLogistics.Application.Shipments.CreateShipment;

internal sealed class CreateShipmentCommandValidator : AbstractValidator<CreateShipmentCommand>
{
    public CreateShipmentCommandValidator()
    {
        RuleFor(x => x.SupplierId)
            .NotEmpty();

        RuleFor(x => x.TrackingNumber)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.OriginCountry)
            .NotEmpty()
            .Length(2);

        RuleFor(x => x.ExpectedArrivalAtUtc)
            .NotEmpty();

        // Omitted lines preserve the legacy header-only draft endpoint.
        // When lines are supplied, validate the entire payload before any write.
        RuleFor(x => x.Lines)
            .NotEmpty()
            .When(x => x.Lines is not null);

        RuleForEach(x => x.Lines!)
            .NotNull()
            .SetValidator(new ShipmentLineDetailsValidator<ShipmentLineInput>());

        When(x => x.Freight is not null, () =>
        {
            RuleFor(x => x.Freight!.ContainerNumber).MaximumLength(50);
            RuleFor(x => x.Freight!.BillOfLadingNumber).MaximumLength(100);
            RuleFor(x => x.Freight!.PortOfLoading).MaximumLength(150);
            RuleFor(x => x.Freight!.PortOfDischarge).MaximumLength(150);
            RuleFor(x => x.Freight!.VesselName).MaximumLength(150);
            RuleFor(x => x.Freight!.VoyageNumber).MaximumLength(100);
        });
    }
}
