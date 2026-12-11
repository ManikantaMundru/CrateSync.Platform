using System.Security.Claims;
using System.Text.Json;
using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Api.Extensions;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Finance.Application.Settings;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Tenancy.Application.Tenants.PatchSettings;
using CrateSync.Platform.Tenancy.Application.Tenants.GetTenant;
using CrateSync.Platform.Tenancy.Contracts;
using FluentValidation;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

// Transitional consolidated representation. Legacy GET/PUT routes retain their
// existing contracts until all clients have migrated.
[ApiController]
[Authorize]
[Route("api/tenant/settings")]
public sealed class ConsolidatedTenantSettingsController(
    ITenantContext tenantContext,
    ICurrentTenantAccessService access,
    IAuthorizationService authorization,
    ITenantSettingsProvider provider,
    IFinanceSettingsService finance,
    ISender sender) : ControllerBase
{
    private static readonly HashSet<string> CompanyFields = new(StringComparer.Ordinal)
    {
        "legalName", "registrationNumber", "taxNumber", "billingAddress", "email", "phone", "logoUrl", "brandColour"
    };
    private static readonly HashSet<string> RegionalFields = new(StringComparer.Ordinal)
    {
        "baseCurrency", "countryCode", "locale", "timeZone", "dateFormat"
    };
    private static readonly HashSet<string> FinanceFields = new(StringComparer.Ordinal)
    {
        "defaultPaymentTermsDays", "sequentialInvoices", "sequentialCreditNotes", "invoicePrefix",
        "creditNotePrefix", "numberFormat", "defaultTaxRate", "taxInclusivePricing",
        "bankDetails", "paymentInstructions", "invoiceFooter"
    };
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    [HttpGet("all")]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant || !await access.HasTenantAccessAsync(cancellationToken))
            return Forbid();

        var canManageTenant = (await authorization.AuthorizeAsync(User, null, AuthorizationPolicies.TenantAdmin)).Succeeded;
        var canManageFinance = await access.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken);
        var settings = await provider.GetAsync(tenantContext.TenantId, cancellationToken);
        if (settings is null)
            return NotFound();

        var response = new Dictionary<string, object?>
        {
            ["tenantId"] = settings.TenantId,
            ["regional"] = new { settings.BaseCurrency, settings.CountryCode, settings.Locale, settings.TimeZone, settings.DateFormat },
            ["branding"] = new { settings.BrandColour },
            ["terminology"] = settings.GetTerminology(),
            ["canManageTenant"] = canManageTenant,
            ["canManageFinance"] = canManageFinance
        };
        if (canManageTenant)
        {
            var tenant = await sender.Send(new GetTenantQuery(tenantContext.TenantId), cancellationToken);
            if (tenant.IsFailure)
                return this.ToProblem(tenant.Error);
            response["company"] = new
            {
                tenant.Value.Name, settings.LegalName, settings.RegistrationNumber, settings.TaxNumber,
                settings.BillingAddress, settings.Email, settings.Phone, settings.LogoUrl, settings.BrandColour
            };
        }
        if (canManageFinance)
            response["finance"] = await finance.GetAsync(tenantContext.TenantId, cancellationToken);

        Response.Headers.CacheControl = "no-store";
        return Ok(response);
    }

    [HttpPatch]
    [RequestSizeLimit(32 * 1024)]
    public async Task<IActionResult> Patch([FromBody] JsonElement body, CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant || !await access.HasTenantAccessAsync(cancellationToken))
            return Forbid();
        if (body.ValueKind != JsonValueKind.Object)
            return BadRequest(new { title = "Settings must be a JSON object." });

        Dictionary<string, string?>? company = null;
        Dictionary<string, string?>? regional = null;
        Dictionary<string, string?>? terminology = null;
        JsonElement? financePatch = null;
        var sections = new HashSet<string>(StringComparer.Ordinal);
        foreach (var property in body.EnumerateObject())
        {
            if (!sections.Add(property.Name) || property.Value.ValueKind != JsonValueKind.Object)
                return BadRequest(new { title = "Settings sections must be unique JSON objects." });
            switch (property.Name)
            {
                case "company":
                    if (!TryReadStrings(property.Value, CompanyFields, out company))
                        return InvalidSection(property.Name);
                    break;
                case "regional":
                    if (!TryReadStrings(property.Value, RegionalFields, out regional))
                        return InvalidSection(property.Name);
                    break;
                case "terminology":
                    if (!TryReadStrings(property.Value, null, out terminology))
                        return InvalidSection(property.Name);
                    break;
                case "finance":
                    financePatch = property.Value;
                    break;
                default:
                    return InvalidSection(property.Name);
            }
        }
        if (sections.Count == 0)
            return BadRequest(new { title = "Supply at least one settings section." });

        var hasTenantPatch = company is not null || regional is not null || terminology is not null;
        if (hasTenantPatch && !(await authorization.AuthorizeAsync(User, null, AuthorizationPolicies.TenantAdmin)).Succeeded)
            return Forbid();
        if (financePatch.HasValue && !await access.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();

        // Keep separate module commits honest: no mixed-module writes in one request.
        if (hasTenantPatch && financePatch.HasValue)
            return BadRequest(new { title = "Save Finance and tenant configuration in separate requests." });

        if (financePatch.HasValue)
        {
            if (!Guid.TryParse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ||
                actor == Guid.Empty)
                return Forbid();

            var existing = await finance.GetAsync(tenantContext.TenantId, cancellationToken);
            var values = JsonSerializer.SerializeToElement(existing, JsonOptions)
                .EnumerateObject().ToDictionary(property => property.Name, property => property.Value);
            var supplied = new HashSet<string>(StringComparer.Ordinal);
            foreach (var property in financePatch.Value.EnumerateObject())
            {
                if (!FinanceFields.Contains(property.Name) || !supplied.Add(property.Name))
                    return InvalidSection("finance");
                if (property.Value.ValueKind == JsonValueKind.Null && property.Name is
                    ("sequentialInvoices" or "sequentialCreditNotes" or "taxInclusivePricing" or "invoicePrefix" or "creditNotePrefix" or "numberFormat"))
                    return InvalidSection("finance");
                values[property.Name] = property.Value;
            }

            FinanceSettingsData? updated;
            try
            {
                updated = JsonSerializer.Deserialize<FinanceSettingsData>(
                    JsonSerializer.Serialize(values, JsonOptions), JsonOptions)?.Normalize();
            }
            catch (JsonException)
            {
                return InvalidSection("finance");
            }
            if (updated is null || !updated.IsValid())
                return InvalidSection("finance");
            await finance.SaveAsync(tenantContext.TenantId, updated, actor, cancellationToken);
        }
        else
        {
            try
            {
                var result = await sender.Send(new PatchTenantSettingsCommand(tenantContext.TenantId,
                    company, regional, terminology), cancellationToken);
                if (result.IsFailure)
                    return this.ToProblem(result.Error);
            }
            catch (ValidationException exception)
            {
                return BadRequest(new ValidationProblemDetails(exception.Errors
                    .GroupBy(error => error.PropertyName)
                    .ToDictionary(group => group.Key, group => group.Select(error => error.ErrorMessage).ToArray())));
            }
        }

        return NoContent();
    }

    private BadRequestObjectResult InvalidSection(string section) =>
        BadRequest(new { title = $"Invalid settings in section '{section}'." });

    private static bool TryReadStrings(JsonElement element, HashSet<string>? allowed,
        out Dictionary<string, string?> values)
    {
        values = new(StringComparer.Ordinal);
        foreach (var property in element.EnumerateObject())
        {
            if ((allowed is not null && !allowed.Contains(property.Name)) ||
                property.Value.ValueKind is not (JsonValueKind.String or JsonValueKind.Null) ||
                !values.TryAdd(property.Name, property.Value.GetString()))
                return false;
        }
        return true;
    }
}
