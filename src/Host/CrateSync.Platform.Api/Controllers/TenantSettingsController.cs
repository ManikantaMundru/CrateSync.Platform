using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Api.Extensions;
using CrateSync.Platform.Api.Requests.Tenancy;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Tenancy.Application.Tenants.GetTenant;
using CrateSync.Platform.Tenancy.Application.Tenants.UpdateCompanySettings;
using CrateSync.Platform.Tenancy.Application.Tenants.UpdateRegionalSettings;
using CrateSync.Platform.Tenancy.Contracts;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Route("api/tenant/settings")]
[Authorize(Policy = AuthorizationPolicies.TenantAdmin)]
public sealed class TenantSettingsController(
    ITenantContext tenantContext,
    ISender sender,
    ITenantSettingsProvider settingsProvider) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetTenantQuery(tenantContext.TenantId),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : Ok(result.Value);
    }

    [HttpPut]
    public async Task<IActionResult> Update(
        UpdateCompanySettingsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateCompanySettingsCommand(
                tenantContext.TenantId,
                request.LegalName,
                request.RegistrationNumber,
                request.TaxNumber,
                request.BillingAddress,
                request.Email,
                request.Phone,
                request.LogoUrl,
                request.BrandColour),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }
    [HttpGet("regional")]
    public async Task<IActionResult> GetRegional(CancellationToken cancellationToken)
    {
        var settings = await settingsProvider.GetAsync(tenantContext.TenantId, cancellationToken);
        return settings is null
            ? NotFound()
            : Ok(new
            {
                settings.BaseCurrency,
                settings.CountryCode,
                settings.Locale,
                settings.TimeZone,
                settings.DateFormat
            });
    }

    [HttpPut("regional")]
    public async Task<IActionResult> UpdateRegional(
        UpdateRegionalSettingsRequest request,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new UpdateRegionalSettingsCommand(
                tenantContext.TenantId,
                request.BaseCurrency,
                request.CountryCode,
                request.Locale,
                request.TimeZone,
                request.DateFormat),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }
}
