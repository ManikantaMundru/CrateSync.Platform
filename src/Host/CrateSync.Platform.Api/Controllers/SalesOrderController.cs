using System.Security.Claims;
using CrateSync.Platform.Identity.Domain.Authorization;
using CrateSync.Platform.Inventory.Application.Stock.PlanFifoAllocation;
using CrateSync.Platform.Inventory.Application.Stock.GetStock;
using CrateSync.Platform.Api.Authorization;
using CrateSync.Platform.Api.Extensions;
using CrateSync.Platform.Api.Requests.Sales;
using CrateSync.Platform.Sales.Application.Orders.AddOrderLine;
using CrateSync.Platform.Sales.Application.Orders.CancelOrder;
using CrateSync.Platform.Sales.Application.Orders.ConfirmOrder;
using CrateSync.Platform.Sales.Application.Orders.CreateOrder;
using CrateSync.Platform.Sales.Application.Orders.FulfilOrder;
using CrateSync.Platform.Sales.Application.Orders.GetOrder;
using CrateSync.Platform.Sales.Application.Orders.RemoveOrderLine;
using CrateSync.Platform.Sales.Application.Orders.RequestDispatchOrder;
using CrateSync.Platform.Sales.Application.Orders.SearchOrders;
using CrateSync.Platform.Sales.Application.Orders.UpdateOrderLine;
using CrateSync.Platform.Sales.Domain.Orders;
using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace CrateSync.Platform.Api.Controllers;

[ApiController]
[Route("api/sales-orders")]
public sealed class SalesOrderController(
    ISender sender,
    ICurrentTenantAccessService accessService)
    : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Create(
        [FromBody] CreateSalesOrderRequest request,
        CancellationToken cancellationToken)
    {
        if (!await accessService.CanAdminWarehouseAsync(
                request.WarehouseId,
                cancellationToken))
        {
            return Forbid();
        }

        var result = await sender.Send(
            new CreateSalesOrderCommand(
                request.CustomerId,
                request.WarehouseId,
                request.OrderNumber,
                request.AddressLine1,
                request.AddressLine2,
                request.City,
                request.Province,
                request.PostalCode,
                request.Country),
            cancellationToken);

        if (result.IsFailure)
            return this.ToProblem(result.Error);

        return CreatedAtAction(
            nameof(Get),
            new { id = result.Value },
            result.Value);
    }

    [HttpPost("{id:guid}/lines")]
    public async Task<IActionResult> AddLine(
        Guid id,
        [FromBody] AddSalesOrderLineRequest request,
        CancellationToken cancellationToken)
    {
        var accessResult =
            await EnsureOrderOperationAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        var result = await sender.Send(
            new AddSalesOrderLineCommand(
                id,
                request.ProductVarietyId,
                request.Quantity,
                request.PackSize,
                request.UnitPrice,
                request.Currency,
                request.OriginCountry),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : StatusCode(
                StatusCodes.Status201Created,
                result.Value);
    }

    public sealed record AddBatchLineRequest(Guid ProductVarietyId, string OriginCountry, Guid BatchId, int Quantity);

    [HttpPost("{id:guid}/batch-lines")]
    public async Task<IActionResult> AddBatchLine(Guid id, [FromBody] AddBatchLineRequest request, CancellationToken cancellationToken)
    {
        var order = await sender.Send(new GetSalesOrderQuery(id), cancellationToken);
        if (order.IsFailure)
            return this.ToProblem(order.Error);
        if (!await accessService.CanAdminWarehouseAsync(order.Value.WarehouseId, cancellationToken))
            return Forbid();
        if (request.BatchId == Guid.Empty || request.Quantity <= 0 || string.IsNullOrWhiteSpace(request.OriginCountry))
            return BadRequest();
        var stock = await sender.Send(
            new GetStockQuery(
                order.Value.WarehouseId,
                request.ProductVarietyId,
                request.OriginCountry,
                request.BatchId
            ),
            cancellationToken
        );
        if (stock.IsFailure)
            return this.ToProblem(stock.Error);
        var row = stock.Value;
        if (row.Available < request.Quantity || row.SellingPrice is not > 0 || string.IsNullOrWhiteSpace(row.SellingCurrency) ||
            string.IsNullOrWhiteSpace(row.BatchCode) || (row.PackWeightKg.HasValue == row.FruitsPerPack.HasValue))
            return Conflict(new { title = "Stock is insufficient, unpriced or unclassified." });
        var result = await sender.Send(new AddSalesOrderLineCommand(id, row.ProductVarietyId, request.Quantity,
            row.PackWeightKg ?? (decimal)row.FruitsPerPack!.Value, row.SellingPrice.Value, row.SellingCurrency, row.OriginCountry, row.BatchId, row.BatchCode, row.FruitsPerPack), cancellationToken);
        return result.IsFailure ? this.ToProblem(result.Error) : StatusCode(201, result.Value);
    }

    public sealed record FifoOrderRequest(
        Guid ProductVarietyId,
        string OriginCountry,
        int Quantity,
        decimal? PackWeightKg,
        int? FruitsPerPack,
        string Currency
    );
    public sealed record ApplyFifoOrderRequest(FifoOrderRequest Selection, IReadOnlyCollection<FifoAllocationLine> ExpectedLines);

    [HttpPost("{id:guid}/fifo-preview")]
    public async Task<IActionResult> PreviewFifo(Guid id, [FromBody] FifoOrderRequest request, CancellationToken cancellationToken)
    {
        var order = await sender.Send(new GetSalesOrderQuery(id), cancellationToken);
        if (order.IsFailure)
            return this.ToProblem(order.Error);
        if (!await accessService.CanAdminWarehouseAsync(order.Value.WarehouseId, cancellationToken))
            return Forbid();
        if (!ValidFifo(request))
            return BadRequest(new { title = "Invalid FIFO selection." });
        if (order.Value.Status != "Draft"
            || (order.Value.Currency is not null
            && order.Value.Currency != request.Currency.Trim().ToUpperInvariant()))
            return Conflict(new { title = "FIFO requires a draft order with matching currency." });
        return Ok(await sender.Send(BuildFifoQuery(order.Value, request), cancellationToken));
    }

    [HttpPost("{id:guid}/fifo-lines")]
    public async Task<IActionResult> ApplyFifo(Guid id, [FromBody] ApplyFifoOrderRequest request, CancellationToken cancellationToken)
    {
        var order = await sender.Send(new GetSalesOrderQuery(id), cancellationToken);
        if (order.IsFailure)
            return this.ToProblem(order.Error);
        if (!await accessService.CanAdminWarehouseAsync(order.Value.WarehouseId, cancellationToken))
            return Forbid();
        if (request.Selection is null
            || !ValidFifo(request.Selection)
            || request.ExpectedLines is null)
            return BadRequest(new { title = "Invalid FIFO selection." });
        var selection = request.Selection;
        if (order.Value.Status != "Draft"
            || (order.Value.Currency is not null
            && order.Value.Currency != selection.Currency.Trim().ToUpperInvariant()))
            return Conflict(new { title = "FIFO requires a draft order with matching currency." });
        var plan = await sender.Send(BuildFifoQuery(order.Value, selection), cancellationToken);
        if (plan.Shortfall != 0 || !plan.Lines.SequenceEqual(request.ExpectedLines))
            return Conflict(new
            {
                title = "Availability or selling prices changed, or stock is insufficient. Preview allocation again."
            });
        var lines = plan.Lines
            .Select(x => new FifoSalesLine(
            x.BatchId,
            x.BatchCode!,
            x.Quantity,
            selection.PackWeightKg ?? (decimal)selection.FruitsPerPack!.Value,
            selection.FruitsPerPack,
            x.SellingPrice
        )).ToArray();
        var result = await sender.Send(
            new AddFifoLinesCommand(
                id,
                order.Value.WarehouseId,
                selection.ProductVarietyId,
                selection.OriginCountry.Trim().ToUpperInvariant(),
                selection.Currency.Trim().ToUpperInvariant(),
                lines
            ),
            cancellationToken
        );
        return result.IsFailure ? this.ToProblem(result.Error) : NoContent();
    }

    private static bool ValidFifo(FifoOrderRequest r) => r.ProductVarietyId != Guid.Empty && r.Quantity > 0 &&
        !string.IsNullOrWhiteSpace(r.OriginCountry) && r.OriginCountry.Trim().Length == 2 &&
        !string.IsNullOrWhiteSpace(r.Currency) && r.Currency.Trim().Length == 3 &&
        r.PackWeightKg.HasValue != r.FruitsPerPack.HasValue && r.PackWeightKg is not <= 0 && r.FruitsPerPack is not <= 0;

    private static PlanFifoAllocationQuery BuildFifoQuery(SalesOrderResponse order, FifoOrderRequest request) =>
        new(order.WarehouseId, request.ProductVarietyId, request.OriginCountry, request.Quantity, request.PackWeightKg, request.FruitsPerPack, request.Currency,
            order.Lines
                .Where(l => l.ProductVarietyId == request.ProductVarietyId
                && l.OriginCountry == request.OriginCountry.Trim().ToUpperInvariant())
                .Select(l => l.BatchId).ToArray());

    [HttpPut("{id:guid}/lines/{lineId:guid}")]
    public async Task<IActionResult> UpdateLine(
        Guid id,
        Guid lineId,
        [FromBody] UpdateSalesOrderLineRequest request,
        CancellationToken cancellationToken)
    {
        var accessResult =
            await EnsureOrderOperationAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        var result = await sender.Send(
            new UpdateSalesOrderLineCommand(
                id,
                lineId,
                request.Quantity,
                request.PackSize,
                request.UnitPrice,
                request.Currency),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }

    public sealed record ChangeQuantityRequest(int Quantity);

    [HttpPatch("{id:guid}/lines/{lineId:guid}/quantity")]
    public async Task<IActionResult> ChangeQuantity(
        Guid id,
        Guid lineId,
        [FromBody] ChangeQuantityRequest request,
        CancellationToken cancellationToken
    )
    {
        var order = await sender.Send(new GetSalesOrderQuery(id), cancellationToken);
        if (order.IsFailure)
            return this.ToProblem(order.Error);
        if (!await accessService.CanAdminWarehouseAsync(order.Value.WarehouseId, cancellationToken))
            return Forbid();
        if (request.Quantity <= 0)
            return BadRequest(new { title = "Quantity must be positive." });
        if (order.Value.Status != "Draft")
            return Conflict(new { title = "Only draft orders can be edited." });
        var line = order.Value.Lines.SingleOrDefault(x => x.Id == lineId);
        if (line is null)
            return NotFound();
        var stock = await sender.Send(
            new GetStockQuery(
                order.Value.WarehouseId,
                line.ProductVarietyId,
                line.OriginCountry,
                line.BatchId
            ),
            cancellationToken
        );
        if (stock.IsFailure)
            return this.ToProblem(stock.Error);
        if (request.Quantity > stock.Value.Available)
            return Conflict(new { title = "Quantity exceeds available stock." });
        var result = await sender.Send(new ChangeSalesLineQuantityCommand(id, lineId, request.Quantity), cancellationToken);
        return result.IsFailure ? this.ToProblem(result.Error) : NoContent();
    }

    [HttpDelete("{id:guid}/lines/{lineId:guid}")]
    public async Task<IActionResult> RemoveLine(
        Guid id,
        Guid lineId,
        CancellationToken cancellationToken)
    {
        var accessResult =
            await EnsureOrderOperationAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        var result = await sender.Send(
            new RemoveSalesOrderLineCommand(
                id,
                lineId),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }

    [HttpPatch("{id:guid}/confirm")]
    public async Task<IActionResult> Confirm(
        Guid id,
        CancellationToken cancellationToken)
    {
        var accessResult =
            await EnsureOrderOperationAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        var result = await sender.Send(
            new ConfirmSalesOrderCommand(id),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }

    public sealed record CreditOverrideRequest(string Reason, decimal OrderTotal, string Currency, DateTimeOffset OrderUpdatedAtUtc);

    [HttpPatch("{id:guid}/confirm-credit-override")]
    public async Task<IActionResult> ConfirmCreditOverride(Guid id, CreditOverrideRequest request, CancellationToken cancellationToken)
    {
        if (!await accessService.HasPermissionAsync(TenantPermission.ManageFinancialRoles, cancellationToken))
            return Forbid();
        var accessResult = await EnsureOrderOperationAccessAsync(id, cancellationToken);
        if (accessResult is not null)
            return accessResult;
        if (!Guid.TryParse(
            User.FindFirstValue("sub") ?? User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var actor
        )
            || actor == Guid.Empty)
            return Forbid();
        if (string.IsNullOrWhiteSpace(request.Reason)
            || request.Reason.Trim().Length > 500
            || request.OrderUpdatedAtUtc == default
            || request.OrderTotal <= 0
            || string.IsNullOrWhiteSpace(request.Currency))
            return BadRequest(new { title = "A valid reason and reviewed order amount/currency are required." });
        var result = await sender.Send(
            new ConfirmSalesOrderCommand(
                id,
                actor,
                request.Reason,
                request.OrderTotal,
                request.Currency,
                request.OrderUpdatedAtUtc
            ),
            cancellationToken
        );
        return result.IsFailure ? this.ToProblem(result.Error) : NoContent();
    }

    [HttpPatch("{id:guid}/dispatch")]
    public async Task<IActionResult> Dispatch(
        Guid id,
        CancellationToken cancellationToken)
    {
        var accessResult =
            await EnsureOrderOperationAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        var result = await sender.Send(
            new RequestDispatchSalesOrderCommand(id),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }

    [HttpPatch("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(
        Guid id,
        CancellationToken cancellationToken)
    {
        var accessResult =
            await EnsureOrderOperationAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        var result = await sender.Send(
            new CancelSalesOrderCommand(id),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }

    [HttpPatch("{id:guid}/fulfil")]
    public async Task<IActionResult> Fulfil(
        Guid id,
        CancellationToken cancellationToken)
    {
        var accessResult =
            await EnsureOrderOperationAccessAsync(
                id,
                cancellationToken);

        if (accessResult is not null)
            return accessResult;

        var result = await sender.Send(
            new FulfilSalesOrderCommand(id),
            cancellationToken);

        return result.IsFailure
            ? this.ToProblem(result.Error)
            : NoContent();
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(
        Guid id,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new GetSalesOrderQuery(id),
            cancellationToken);

        if (result.IsFailure)
            return this.ToProblem(result.Error);

        if (!await accessService.CanReadWarehouseAsync(
                result.Value.WarehouseId,
                cancellationToken))
        {
            return Forbid();
        }

        return Ok(result.Value);
    }

    [HttpGet]
    public async Task<IActionResult> Search(
        [FromQuery] SalesOrderStatus? status,
        [FromQuery] Guid? customerId,
        CancellationToken cancellationToken)
    {
        var result = await sender.Send(
            new SearchSalesOrdersQuery(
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

        return Ok(
            result.Where(
                x =>
                    assignedWarehouseIds.Contains(
                        x.WarehouseId)));
    }

    private async Task<IActionResult?>
        EnsureOrderOperationAccessAsync(
            Guid orderId,
            CancellationToken cancellationToken)
    {
        var order =
            await sender.Send(
                new GetSalesOrderQuery(orderId),
                cancellationToken);

        if (order.IsFailure)
            return this.ToProblem(order.Error);

        return await accessService.CanAdminWarehouseAsync(
                order.Value.WarehouseId,
                cancellationToken)
            ? null
            : Forbid();
    }
}
