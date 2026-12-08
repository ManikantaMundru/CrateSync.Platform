using System.Globalization;
using FluentValidation;

namespace CrateSync.Platform.Tenancy.Application.Tenants.UpdateRegionalSettings;

internal sealed class UpdateRegionalSettingsCommandValidator
    : AbstractValidator<UpdateRegionalSettingsCommand>
{
    private static readonly HashSet<string> CurrencyCodes = CultureInfo
        .GetCultures(CultureTypes.SpecificCultures)
        .Select(culture => new RegionInfo(culture.Name).ISOCurrencySymbol)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static readonly HashSet<string> CountryCodes = CultureInfo
        .GetCultures(CultureTypes.SpecificCultures)
        .Select(culture => new RegionInfo(culture.Name).TwoLetterISORegionName)
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public UpdateRegionalSettingsCommandValidator()
    {
        RuleFor(x => x.TenantId).NotEmpty();

        RuleFor(x => x.BaseCurrency)
            .MaximumLength(3)
            .Must(value => CurrencyCodes.Contains(value!.Trim()))
            .WithMessage("Select a supported ISO currency code.")
            .When(x => !string.IsNullOrWhiteSpace(x.BaseCurrency));

        RuleFor(x => x.CountryCode)
            .MaximumLength(2)
            .Must(value => CountryCodes.Contains(value!.Trim()))
            .WithMessage("Select a supported country code.")
            .When(x => !string.IsNullOrWhiteSpace(x.CountryCode));

        RuleFor(x => x.Locale)
            .MaximumLength(35)
            .Must(value => CultureInfo.GetCultures(CultureTypes.SpecificCultures)
                .Any(culture => string.Equals(culture.Name, value!.Trim(), StringComparison.OrdinalIgnoreCase)))
            .WithMessage("Select a supported locale.")
            .When(x => !string.IsNullOrWhiteSpace(x.Locale));

        RuleFor(x => x.TimeZone)
            .MaximumLength(100)
            .Must(value => TimeZoneInfo.TryFindSystemTimeZoneById(value!.Trim(), out _))
            .WithMessage("Select a supported timezone.")
            .When(x => !string.IsNullOrWhiteSpace(x.TimeZone));

        RuleFor(x => x.DateFormat)
            .Must(value => value?.Trim() is "dd/MM/yyyy" or "yyyy-MM-dd" or "MM/dd/yyyy" or "yyyy/MM/dd")
            .WithMessage("Select a supported date format.")
            .When(x => !string.IsNullOrWhiteSpace(x.DateFormat));
    }
}
