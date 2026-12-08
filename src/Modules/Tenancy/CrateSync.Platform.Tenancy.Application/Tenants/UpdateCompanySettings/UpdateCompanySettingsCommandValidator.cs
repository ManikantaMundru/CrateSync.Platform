using FluentValidation;

namespace CrateSync.Platform.Tenancy.Application.Tenants.UpdateCompanySettings;

internal sealed class UpdateCompanySettingsCommandValidator
    : AbstractValidator<UpdateCompanySettingsCommand>
{
    public UpdateCompanySettingsCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();
        RuleFor(x => x.LegalName).MaximumLength(200);
        RuleFor(x => x.RegistrationNumber).MaximumLength(100);
        RuleFor(x => x.TaxNumber).MaximumLength(100);
        RuleFor(x => x.BillingAddress).MaximumLength(500);
        RuleFor(x => x.Email).MaximumLength(254);
        RuleFor(x => x.Phone).MaximumLength(50);
        RuleFor(x => x.LogoUrl).MaximumLength(1000);
        RuleFor(x => x.BrandColour).MaximumLength(7);

        RuleFor(x => x.Email)
            .EmailAddress()
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.LogoUrl)
            .Must(value => Uri.TryCreate(value, UriKind.Absolute, out var uri)
                && uri.Scheme == Uri.UriSchemeHttps
                && !string.IsNullOrWhiteSpace(uri.Host)
                && string.IsNullOrEmpty(uri.UserInfo))
            .WithMessage("Logo URL must be an HTTPS URL without credentials.")
            .When(x => !string.IsNullOrWhiteSpace(x.LogoUrl));

        RuleFor(x => x.BrandColour)
            .Matches("^#[0-9a-fA-F]{6}$")
            .When(x => !string.IsNullOrWhiteSpace(x.BrandColour));
    }
}
