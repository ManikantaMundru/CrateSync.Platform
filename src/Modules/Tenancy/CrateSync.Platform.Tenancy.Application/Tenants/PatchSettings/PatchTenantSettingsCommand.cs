using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.Tenancy.Application.Abstractions;
using CrateSync.Platform.Tenancy.Application.Tenants.Common;
using CrateSync.Platform.Tenancy.Application.Tenants.UpdateCompanySettings;
using CrateSync.Platform.Tenancy.Application.Tenants.UpdateRegionalSettings;
using CrateSync.Platform.Tenancy.Application.Tenants.UpdateTerminology;
using CrateSync.Platform.Tenancy.Domain.Tenants;
using FluentValidation;

namespace CrateSync.Platform.Tenancy.Application.Tenants.PatchSettings;

public sealed record PatchTenantSettingsCommand(Guid TenantId,
    IReadOnlyDictionary<string, string?>? Company,
    IReadOnlyDictionary<string, string?>? Regional,
    IReadOnlyDictionary<string, string?>? Terminology) : ICommand<Result>;

internal sealed class PatchTenantSettingsCommandHandler(
    ITenantRepository repository,
    ITenancyUnitOfWork unitOfWork,
    TimeProvider clock,
    ITenantSettingsCacheInvalidator cache,
    IValidator<UpdateCompanySettingsCommand> companyValidator,
    IValidator<UpdateRegionalSettingsCommand> regionalValidator,
    IValidator<UpdateTerminologyCommand> terminologyValidator)
    : ICommandHandler<PatchTenantSettingsCommand, Result>
{
    public async Task<Result> Handle(PatchTenantSettingsCommand request, CancellationToken cancellationToken)
    {
        var tenant = await repository.GetByIdAsync(TenantId.From(request.TenantId), cancellationToken);
        if (tenant is null)
            return Result.Failure(TenantErrors.NotFound);

        UpdateCompanySettingsCommand? company = null;
        UpdateRegionalSettingsCommand? regional = null;
        UpdateTerminologyCommand? terminology = null;
        var current = tenant.Settings;

        if (request.Company is { } companyFields)
        {
            company = new(request.TenantId,
                Read(companyFields, "legalName", current.LegalName),
                Read(companyFields, "registrationNumber", current.RegistrationNumber),
                Read(companyFields, "taxNumber", current.TaxNumber),
                Read(companyFields, "billingAddress", current.BillingAddress),
                Read(companyFields, "email", current.Email),
                Read(companyFields, "phone", current.Phone),
                Read(companyFields, "logoUrl", current.LogoUrl),
                Read(companyFields, "brandColour", current.BrandColour));
            await companyValidator.ValidateAndThrowAsync(company, cancellationToken);
        }

        if (request.Regional is { } regionalFields)
        {
            regional = new(request.TenantId,
                Read(regionalFields, "baseCurrency", current.BaseCurrency),
                Read(regionalFields, "countryCode", current.CountryCode),
                Read(regionalFields, "locale", current.Locale),
                Read(regionalFields, "timeZone", current.TimeZone),
                Read(regionalFields, "dateFormat", current.DateFormat));
            await regionalValidator.ValidateAndThrowAsync(regional, cancellationToken);
        }

        if (request.Terminology is { } labels)
        {
            var merged = string.IsNullOrWhiteSpace(current.TerminologyJson)
                ? new Dictionary<string, string?>()
                : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string?>>(current.TerminologyJson)
                    ?? new Dictionary<string, string?>();
            foreach (var label in labels)
                merged[label.Key] = label.Value;
            terminology = new(request.TenantId, merged);
            await terminologyValidator.ValidateAndThrowAsync(terminology, cancellationToken);
        }

        // All requested sections are validated before changing the tracked aggregate.
        var now = clock.GetUtcNow();
        if (company is not null)
            tenant.UpdateCompanySettings(company.LegalName, company.RegistrationNumber, company.TaxNumber,
                company.BillingAddress, company.Email, company.Phone, company.LogoUrl, company.BrandColour, now);
        if (regional is not null)
            tenant.UpdateRegionalSettings(regional.BaseCurrency, regional.CountryCode, regional.Locale,
                regional.TimeZone, regional.DateFormat, now);
        if (terminology is not null)
            tenant.UpdateTerminology(terminology.Labels, now);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        cache.Invalidate(request.TenantId);
        return Result.Success();
    }

    private static string? Read(IReadOnlyDictionary<string, string?> fields, string key, string? existing) =>
        fields.TryGetValue(key, out var value) ? value : existing;
}
