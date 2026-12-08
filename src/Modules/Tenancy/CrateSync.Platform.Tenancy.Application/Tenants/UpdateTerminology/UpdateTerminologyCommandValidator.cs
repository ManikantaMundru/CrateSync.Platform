using CrateSync.Platform.Tenancy.Domain.Tenants;
using FluentValidation;

namespace CrateSync.Platform.Tenancy.Application.Tenants.UpdateTerminology;

internal sealed class UpdateTerminologyCommandValidator
    : AbstractValidator<UpdateTerminologyCommand>
{
    public UpdateTerminologyCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();

        RuleFor(x => x.Labels)
            .NotNull()
            .Must(labels => labels is not null &&
                labels.Count <= TenantTerminology.SupportedKeys.Count &&
                labels.All(label => TenantTerminology.IsValid(label.Key, label.Value)))
            .WithMessage("Use supported terminology keys and plain labels of at most 40 characters.");
    }
}
