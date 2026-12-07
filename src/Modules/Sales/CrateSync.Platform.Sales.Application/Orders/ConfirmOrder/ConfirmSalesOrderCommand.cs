using CrateSync.Platform.BuildingBlocks.Application.Commands;
using CrateSync.Platform.BuildingBlocks.Application.Common;

namespace CrateSync.Platform.Sales.Application.Orders.ConfirmOrder;

public sealed record ConfirmSalesOrderCommand(Guid SalesOrderId, Guid? OverrideActor = null, string? OverrideReason = null, decimal? ApprovedOrderTotal = null, string? ApprovedCurrency = null, DateTimeOffset? ApprovedOrderUpdatedAtUtc = null) : ICommand<Result>;
