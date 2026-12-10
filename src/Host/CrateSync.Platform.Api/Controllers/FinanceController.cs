using CrateSync.Platform.Finance.Application.Receivables.IssueCreditNote;
using CrateSync.Platform.Finance.Application.Receivables.RecordCustomerRefund;
using CrateSync.Platform.Finance.Application.Credit;
using CrateSync.Platform.Finance.Application.CashFlow;
using System.Security.Claims;
using CrateSync.Platform.BuildingBlocks.Application;
using CrateSync.Platform.Finance.Application.Receivables.Documents;
using CrateSync.Platform.Finance.Application.Profitability;
using CrateSync.Platform.InboundLogistics.Application.Shipments.Costing;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Api.Extensions;
using CrateSync.Platform.Api.Requests.Finance;
using CrateSync.Platform.Finance.Application.Payables.CreateSupplierInvoice;
using CrateSync.Platform.Finance.Application.Payables.GetSupplierInvoice;
using CrateSync.Platform.Finance.Application.Payables.RecordSupplierPayment;
using CrateSync.Platform.Finance.Application.Payables.SearchSupplierInvoices;
using CrateSync.Platform.Finance.Application.Payables.VoidSupplierInvoice;
using CrateSync.Platform.Finance.Application.Receivables.GetCustomerInvoice;
using CrateSync.Platform.Finance.Application.Receivables.RecordCustomerPayment;
using CrateSync.Platform.Finance.Application.Receivables.SearchCustomerInvoices;
using CrateSync.Platform.Finance.Application.Receivables.VoidCustomerInvoice;
using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.InboundLogistics.Application.Shipments.GetShipment;
using CrateSync.Platform.Sales.Application.Orders.GetOrder;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Route("api/finance")]
public sealed class FinanceController(
    ISender sender,
    ICurrentTenantAccessService accessService)
    : ControllerBase
{
    [HttpGet("credit")]
    public async Task<IActionResult> GetCredit(CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ViewCosts, cancellationToken))
            return Forbid();
        return Ok(await sender.Send(new GetCreditReportQuery(), cancellationToken));
    }

    public sealed record CreditPolicyRequest(string Currency, decimal? CreditLimit, int PaymentTermsDays);

    [HttpPut("credit/{customerId:guid}")]
    public async Task<IActionResult> SetCreditPolicy(Guid customerId, CreditPolicyRequest request, CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();
        if (!Guid.TryParse(
            User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var actor
        )
            || actor == Guid.Empty)
            return Forbid();
        var currency = request.Currency?.Trim().ToUpperInvariant();
        if (currency is null || currency.Length != 3 || currency.Any(c => c < 'A' || c > 'Z') ||
            request.CreditLimit is < 0 or > 9999999999999999.99m ||
            (request.CreditLimit.HasValue && decimal.Round(request.CreditLimit.Value, 2) != request.CreditLimit.Value) ||
            request.PaymentTermsDays is < 0 or > 365)
            return BadRequest(new
            {
                title = "Enter a valid currency, credit limit and payment terms (0–365 days)."
            });
        var saved = await sender.Send(
            new SetCreditPolicyCommand(
                customerId,
                currency,
                request.CreditLimit,
                request.PaymentTermsDays,
                actor
            ),
            cancellationToken
        );
        return saved ? NoContent() : NotFound();
    }

    [HttpGet("cash-flow")]
    public async Task<IActionResult> GetCashFlow([FromQuery] DateTimeOffset fromUtc, [FromQuery] DateTimeOffset toUtc,
        CancellationToken cancellationToken, [FromQuery] string? currency = null, [FromQuery] string? direction = null,
        [FromQuery] string? search = null, [FromQuery] int page = 1, [FromQuery] int pageSize = 25)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ViewCosts, cancellationToken))
            return Forbid();
        if (fromUtc == default || toUtc <= fromUtc || toUtc - fromUtc > TimeSpan.FromDays(366))
            return BadRequest(new { title = "Select a valid reporting period of at most 366 days." });
        currency = string.IsNullOrWhiteSpace(currency) ? null : currency.Trim().ToUpperInvariant();
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if ((currency is not null && (currency.Length != 3 || currency.Any(c => c < 'A' || c > 'Z'))) ||
            direction is not (null or "Receipt" or "Payment") || search?.Length > 100 || page < 1 || pageSize is not (10 or 25 or 50))
            return BadRequest(new { title = "Invalid cash flow filters or pagination." });
        return Ok(await sender.Send(
            new SearchCashFlowQuery(fromUtc, toUtc, currency, direction, search, page, pageSize),
            cancellationToken
        ));
    }

    [HttpGet("profitability")]
    public async Task<IActionResult> GetProfitability([FromQuery] DateTimeOffset fromUtc, [FromQuery] DateTimeOffset toUtc,
        [FromQuery] Guid? warehouseId, [FromQuery] Guid? customerId, CancellationToken cancellationToken, [FromQuery] string dateBasis = "Sales")
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ViewMargins, cancellationToken))
            return Forbid();
        if (fromUtc == default || toUtc <= fromUtc || toUtc - fromUtc > TimeSpan.FromDays(366))
            return BadRequest(new { title = "Select a valid reporting period of at most 366 days." });
        if (dateBasis is not ("Sales" or "Payments"))
            return BadRequest(new { title = "Invalid date basis." });
        var sales = await sender.Send(
            new SearchProfitabilityQuery(fromUtc, toUtc, warehouseId, customerId, dateBasis),
            cancellationToken
        );
        var costs = new Dictionary<Guid, ShipmentCostingResponse?>();
        var lines = new List<ProfitabilityLine>();
        foreach (var sale in sales)
        {
            if (!sale.ShipmentId.HasValue)
            {
                lines.Add(ProfitabilityCalculator.Calculate(sale, null, null, "Original shipment batch could not be verified."));
                continue;
            }
            var shipmentId = sale.ShipmentId.Value;
            if (!costs.TryGetValue(shipmentId, out var costing))
            {
                var result = await sender.Send(new GetShipmentCostingQuery(shipmentId), cancellationToken);
                costing = result.IsFailure ? null : result.Value;
                costs[shipmentId] = costing;
            }
            var cost = costing?.Lines.SingleOrDefault(x => x.LineId == sale.BatchId);
            lines.Add(ProfitabilityCalculator.Calculate(sale, cost?.EffectiveCostPerAcceptedPackage, costing?.Currency,
                costing?.IsComplete == true ? null : "Shipment costing is incomplete or unavailable."));
        }
        return Ok(lines);
    }

    [HttpGet("customer-invoices/{id:guid}")]
    public async Task<IActionResult> GetCustomerInvoice(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ViewCosts, cancellationToken))
            return Forbid();

        var result = await sender.Send(
            new GetCustomerInvoiceQuery(id),
            cancellationToken);

        if (result.IsFailure)
            return this.ToProblem(result.Error);

        var warehouseId =
            await GetSalesOrderWarehouseIdAsync(
                result.Value.SalesOrderId,
                cancellationToken);

        if (!warehouseId.HasValue ||
            !await accessService.CanReadWarehouseAsync(
                warehouseId.Value,
                cancellationToken))
        {
            return Forbid();
        }

        return Ok(result.Value);
    }

    [HttpGet("customer-invoices/{id:guid}/pdf")]
    public async Task<IActionResult> DownloadCustomerInvoice(
        Guid id,
        [FromServices] ITenantContext tenantContext,
        [FromServices] IInvoiceDocumentService documentService,
        [FromServices] IInvoicePdfRenderer renderer,
        CancellationToken cancellationToken)
    {
        if (!tenantContext.HasTenant ||
            !await accessService.HasPermissionAsync(TenantPermission.ViewCosts, cancellationToken))
            return Forbid();

        var result = await sender.Send(new GetCustomerInvoiceQuery(id), cancellationToken);
        if (result.IsFailure)
            return this.ToProblem(result.Error);

        var warehouseId = await GetSalesOrderWarehouseIdAsync(result.Value.SalesOrderId, cancellationToken);
        if (!warehouseId.HasValue ||
            !await accessService.CanReadWarehouseAsync(warehouseId.Value, cancellationToken))
            return Forbid();

        Response.Headers.CacheControl = "no-store";
        if (!renderer.IsConfigured)
            return StatusCode(503, new ProblemDetails
            {
                Title = "PDF generation is not configured",
                Detail = "Configure Documents:QuestPdfLicense with an eligible license."
            });

        var document = await documentService.GetAsync(tenantContext.TenantId, id, cancellationToken);
        if (document is null)
            return NotFound();

        var bytes = renderer.Render(document);
        var safeNumber = new string(document.InvoiceNumber.Select(character =>
            char.IsAsciiLetterOrDigit(character) || character == '-' ? character : '_').ToArray());
        return File(bytes, "application/pdf", $"{safeNumber}.pdf");
    }

    [HttpGet("customer-invoices")]
    public async Task<IActionResult> SearchCustomerInvoices(
        [FromQuery] InvoiceStatus? status,
        [FromQuery] Guid? customerId,
        CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ViewCosts, cancellationToken))
            return Forbid();

        var result = await sender.Send(
            new SearchCustomerInvoicesQuery(
                status,
                customerId),
            cancellationToken);

        if (await accessService.HasTenantWideReadAsync(
                cancellationToken))
        {
            return Ok(result);
        }

        var assignedWarehouseIds =
            await accessService.GetAssignedWarehouseIdsAsync(
                cancellationToken);

        var filtered =
            new List<CustomerInvoiceSummaryResponse>();

        foreach (var invoice in result)
        {
            var warehouseId =
                await GetSalesOrderWarehouseIdAsync(
                    invoice.SalesOrderId,
                    cancellationToken);

            if (warehouseId.HasValue &&
                assignedWarehouseIds.Contains(
                    warehouseId.Value))
            {
                filtered.Add(invoice);
            }
        }

        return Ok(filtered);
    }

    public sealed record RecordCustomerCollectionRequest(
        decimal Amount,
        string Reference,
        DateTimeOffset? PaidAtUtc,
        string? Method,
        string? Notes
    );

    public sealed record CreditNoteRequest(
        Guid SalesOrderLineId,
        int ReturnedQuantity,
        int RestockedQuantity,
        decimal Amount,
        string Reason,
        string Reference
    );

    [HttpPost("customer-invoices/{id:guid}/credit-notes")]
    public async Task<IActionResult> IssueCreditNote(Guid id, CreditNoteRequest request, CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();
        var access = await EnsureCustomerInvoiceAdminAccessAsync(id, cancellationToken);
        if (access is not null)
            return access;
        if (!Guid.TryParse(
            User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var actor
        )
            || actor == Guid.Empty)
            return Forbid();
        // Releasing inspected stock requires operational authority as well as financial authority.
        if (request.RestockedQuantity > 0
            && !await accessService.HasPermissionAsync(TenantPermission.ManageOperations, cancellationToken))
            return Forbid();
        var result = await sender.Send(
            new IssueCreditNoteCommand(
                id,
                request.SalesOrderLineId,
                request.ReturnedQuantity,
                request.RestockedQuantity,
                request.Amount,
                request.Reason,
                request.Reference,
                actor
            ),
            cancellationToken
        );
        return result.IsFailure?this.ToProblem(result.Error): StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpPost("customer-invoices/{id:guid}/payments")]
    public async Task<IActionResult> RecordCustomerPayment(
        Guid id,
        RecordCustomerCollectionRequest request,
        CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();

        var accessResult =
            await EnsureCustomerInvoiceAdminAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        if (!Guid.TryParse(
            User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var actor
        )
            || actor == Guid.Empty)
            return Forbid();
        if (request.Method is not ("Cash" or "BankTransfer" or "UPI" or "Cheque" or "Other"))
            return BadRequest(new { title = "Select a payment method." });
        var result = await sender.Send(
            new RecordCustomerPaymentCommand(
                id,
                request.Amount,
                request.Reference, request.PaidAtUtc, request.Method, request.Notes, actor),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : StatusCode(
                StatusCodes.Status201Created,
                result.Value);
    }

    public sealed record CustomerRefundRequest(decimal Amount, string Reference, string Method,
        string? Notes, DateTimeOffset? RefundedAtUtc);

    [HttpPost("customer-invoices/{id:guid}/refunds")]
    public async Task<IActionResult> RecordCustomerRefund(
        Guid id, CustomerRefundRequest request, CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();

        var denied = await EnsureCustomerInvoiceAdminAccessAsync(id, cancellationToken);
        if (denied is not null)
            return denied;

        if (!Guid.TryParse(User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var actor) || actor == Guid.Empty)
            return Forbid();

        var result = await sender.Send(new RecordCustomerRefundCommand(id, request.Amount,
            request.Reference, request.Method, request.Notes, request.RefundedAtUtc, actor), cancellationToken);

        return result.IsFailure ? this.ToProblem(result.Error) : StatusCode(StatusCodes.Status201Created, result.Value);
    }

    [HttpPatch("customer-invoices/{id:guid}/void")]
    public async Task<IActionResult> VoidCustomerInvoice(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();

        var accessResult =
            await EnsureCustomerInvoiceAdminAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        var result = await sender.Send(
            new VoidCustomerInvoiceCommand(id),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }

    [HttpPost("supplier-invoices")]
    public async Task<IActionResult> CreateSupplierInvoice(
        CreateSupplierInvoiceRequest request,
        CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();

        var shipment =
            await sender.Send(
                new GetShipmentQuery(
                    request.ShipmentId),
                cancellationToken);

        if (shipment.IsFailure)
            return this.ToProblem(shipment.Error);

        if (shipment.Value.SupplierId != request.SupplierId)
            return BadRequest(new { title = "Supplier must match the shipment supplier." });
        if (request.Lines.Any(l => l.ProductVarietyId.HasValue
            && !shipment.Value.Lines.Any(s => s.ProductVarietyId == l.ProductVarietyId.Value)))
            return BadRequest(new { title = "Invoice product must belong to the shipment." });
        if (request.InvoiceDateUtc == default || request.InvoiceDateUtc > DateTimeOffset.UtcNow)
            return BadRequest(new { title = "Select a valid invoice date." });

        var result = await sender.Send(
            new CreateSupplierInvoiceCommand(
                request.SupplierId,
                request.ShipmentId,
                request.InvoiceNumber,
                request.Currency,
                request.InvoiceDateUtc,
                request.Lines.Select(x =>
                    new CreateSupplierInvoiceLine(
                        x.Description,
                        x.ProductVarietyId,
                        x.Quantity,
                        x.UnitCost))
                    .ToArray()),
            cancellationToken);

        if (result.IsFailure)
            return this.ToProblem(result.Error);

        return CreatedAtAction(
            nameof(GetSupplierInvoice),
            new { id = result.Value },
            result.Value);
    }

    [HttpGet("supplier-invoices/{id:guid}")]
    public async Task<IActionResult> GetSupplierInvoice(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ViewCosts, cancellationToken))
            return Forbid();

        var result = await sender.Send(
            new GetSupplierInvoiceQuery(id),
            cancellationToken);

        if (result.IsFailure)
            return this.ToProblem(result.Error);

        return await accessService.HasTenantAccessAsync(
                cancellationToken)
            ? Ok(result.Value)
            : Forbid();
    }

    [HttpGet("supplier-invoices")]
    public async Task<IActionResult> SearchSupplierInvoices(
        [FromQuery] InvoiceStatus? status,
        [FromQuery] Guid? supplierId,
        CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ViewCosts, cancellationToken))
            return Forbid();

        var result = await sender.Send(
            new SearchSupplierInvoicesQuery(
                status,
                supplierId),
            cancellationToken);

        return await accessService.HasTenantAccessAsync(
                cancellationToken)
            ? Ok(result)
            : Forbid();
    }

    [HttpPost("supplier-invoices/{id:guid}/payments")]
    public async Task<IActionResult> RecordSupplierPayment(
        Guid id,
        RecordCustomerCollectionRequest request,
        CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();

        var accessResult =
            await EnsureSupplierInvoiceAdminAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        if (!Guid.TryParse(
            User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var actor
        )
            || actor == Guid.Empty)
            return Forbid();
        if (request.Method is not ("Cash" or "BankTransfer" or "UPI" or "Cheque" or "Other"))
            return BadRequest(new { title = "Select a payment method." });
        var result = await sender.Send(
            new RecordSupplierPaymentCommand(
                id,
                request.Amount,
                request.Reference, request.PaidAtUtc, request.Method, request.Notes, actor),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : StatusCode(
                StatusCodes.Status201Created,
                result.Value);
    }

    [HttpPatch("supplier-invoices/{id:guid}/void")]
    public async Task<IActionResult> VoidSupplierInvoice(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ManageFinance, cancellationToken))
            return Forbid();

        var accessResult =
            await EnsureSupplierInvoiceAdminAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        var result = await sender.Send(
            new VoidSupplierInvoiceCommand(id),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }

    private async Task<IActionResult?>
        EnsureCustomerInvoiceAdminAccessAsync(
            Guid invoiceId,
            CancellationToken cancellationToken)
    {
        var invoice =
            await sender.Send(
                new GetCustomerInvoiceQuery(
                    invoiceId),
                cancellationToken);

        if (invoice.IsFailure)
            return this.ToProblem(
                invoice.Error);

        var warehouseId =
            await GetSalesOrderWarehouseIdAsync(
                invoice.Value.SalesOrderId,
                cancellationToken);

        if (!warehouseId.HasValue)
            return NotFound();

        return await accessService.HasPermissionAsync(
                TenantPermission.ManageFinance,
                cancellationToken)
            ? null
            : Forbid();
    }

    private async Task<IActionResult?>
        EnsureSupplierInvoiceAdminAccessAsync(
            Guid invoiceId,
            CancellationToken cancellationToken)
    {
        var invoice =
            await sender.Send(
                new GetSupplierInvoiceQuery(
                    invoiceId),
                cancellationToken);

        if (invoice.IsFailure)
            return this.ToProblem(
                invoice.Error);

        return await accessService.HasPermissionAsync(TenantPermission.ManageFinance,
                cancellationToken)
            ? null
            : Forbid();
    }

    private async Task<Guid?>
        GetSalesOrderWarehouseIdAsync(
            Guid salesOrderId,
            CancellationToken cancellationToken)
    {
        var order =
            await sender.Send(
                new GetSalesOrderQuery(
                    salesOrderId),
                cancellationToken);

        return order.IsFailure
            ? null
            : order.Value.WarehouseId;
    }
}
