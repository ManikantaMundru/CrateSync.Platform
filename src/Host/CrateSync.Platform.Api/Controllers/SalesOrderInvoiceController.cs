using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Api.Extensions;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Finance.Contracts;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Sales.Application.Orders.GetOrder;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/sales-orders/{orderId:guid}/invoice")]
public sealed class SalesOrderInvoiceController(
    ISender sender,
    ITenantContext tenantContext,
    ICurrentTenantAccessService accessService,
    ISalesInvoiceProvider invoices) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(Guid orderId, CancellationToken cancellationToken)
    {
        var denied = await AuthorizeOrderAsync(orderId, cancellationToken);
        if (denied is not null)
            return denied;

        Response.Headers.CacheControl = "no-store";
        var invoice = await invoices.GetAsync(tenantContext.TenantId, orderId, cancellationToken);
        return invoice is null ? NotFound() : Ok(invoice);
    }

    [HttpGet("pdf")]
    public async Task<IActionResult> Download(Guid orderId, CancellationToken cancellationToken)
    {
        var denied = await AuthorizeOrderAsync(orderId, cancellationToken);
        if (denied is not null)
            return denied;

        Response.Headers.CacheControl = "no-store";
        if (!invoices.IsPdfConfigured)
            return StatusCode(503, new ProblemDetails
            {
                Title = "PDF generation is not configured",
                Detail = "Configure Documents:QuestPdfLicense with an eligible license."
            });

        var pdf = await invoices.GetPdfAsync(tenantContext.TenantId, orderId, cancellationToken);
        return pdf is null ? NotFound() : File(pdf.Content, "application/pdf", pdf.FileName);
    }

    private async Task<IActionResult?> AuthorizeOrderAsync(Guid orderId, CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant)
            return Forbid();

        var order = await sender.Send(new GetSalesOrderQuery(orderId), cancellationToken);
        if (order.IsFailure)
            return this.ToProblem(order.Error);

        var warehouseId = order.Value.WarehouseId;
        if (!await accessService.CanReadWarehouseAsync(warehouseId, cancellationToken))
            return Forbid();

        // Tenant-wide invoice permission or administrative access to this specific warehouse.
        if (!await accessService.HasPermissionAsync(TenantPermission.ViewCustomerInvoices, cancellationToken) &&
            !await accessService.CanAdminWarehouseAsync(warehouseId, cancellationToken))
            return Forbid();

        if (order.Value.Status != "Fulfilled")
            return NotFound();

        return null;
    }
}
