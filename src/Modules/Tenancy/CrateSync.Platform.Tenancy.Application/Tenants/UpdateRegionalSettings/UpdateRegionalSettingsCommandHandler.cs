using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.Tenancy.Application.Abstractions;
using CrateSync.Platform.Tenancy.Application.Tenants.Common;
using CrateSync.Platform.Tenancy.Domain.Tenants;

namespace CrateSync.Platform.Tenancy.Application.Tenants.UpdateRegionalSettings;

internal sealed class UpdateRegionalSettingsCommandHandler(
    ITenantRepository repository,
    ITenancyUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ITenantSettingsCacheInvalidator cache)
    : ICommandHandler<UpdateRegionalSettingsCommand, Result>
{
    public async Task<Result> Handle(
        UpdateRegionalSettingsCommand request,
        CancellationToken cancellationToken)
    {
        var tenant = await repository.GetByIdAsync(TenantId.From(request.TenantId), cancellationToken);
        if (tenant is null)
            return Result.Failure(TenantErrors.NotFound);

        tenant.UpdateRegionalSettings(
            request.BaseCurrency,
            request.CountryCode,
            request.Locale,
            request.TimeZone,
            request.DateFormat,
            timeProvider.GetUtcNow());

        await unitOfWork.SaveChangesAsync(cancellationToken);
        cache.Invalidate(request.TenantId);

        return Result.Success();
    }
}
