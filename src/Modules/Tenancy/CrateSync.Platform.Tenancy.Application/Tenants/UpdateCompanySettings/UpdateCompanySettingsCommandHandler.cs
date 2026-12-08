using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.Tenancy.Application.Abstractions;
using CrateSync.Platform.Tenancy.Application.Tenants.Common;
using CrateSync.Platform.Tenancy.Domain.Tenants;

namespace CrateSync.Platform.Tenancy.Application.Tenants.UpdateCompanySettings;

internal sealed class UpdateCompanySettingsCommandHandler(
    ITenantRepository repository,
    ITenancyUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ITenantSettingsCacheInvalidator cache)
    : ICommandHandler<UpdateCompanySettingsCommand, Result>
{
    public async Task<Result> Handle(
        UpdateCompanySettingsCommand request,
        CancellationToken cancellationToken)
    {
        var tenant = await repository.GetByIdAsync(
            TenantId.From(request.TenantId),
            cancellationToken);

        if (tenant is null)
            return Result.Failure(TenantErrors.NotFound);

        tenant.UpdateCompanySettings(
            request.LegalName,
            request.RegistrationNumber,
            request.TaxNumber,
            request.BillingAddress,
            request.Email,
            request.Phone,
            request.LogoUrl,
            request.BrandColour,
            timeProvider.GetUtcNow());

        await unitOfWork.SaveChangesAsync(cancellationToken);

        cache.Invalidate(request.TenantId);

        return Result.Success();
    }
}
