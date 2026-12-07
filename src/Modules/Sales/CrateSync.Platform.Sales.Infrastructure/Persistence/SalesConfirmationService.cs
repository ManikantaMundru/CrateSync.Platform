using System.Data;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.Sales.Application.Orders.Common;
using CrateSync.Platform.Sales.Application.Orders.ConfirmOrder;
using CrateSync.Platform.Sales.Domain.Orders;
using Dapper;
using MediatR;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CrateSync.Platform.Sales.Infrastructure.Persistence;

internal sealed class SalesConfirmationService(
    SalesDbContext db,
    IPublisher publisher,
    TimeProvider clock,
    ISalesCreditOverrideAuthorization authorization
) : ISalesConfirmationService
{
    public async Task<Result> ConfirmAsync(Guid tenantId, ConfirmSalesOrderCommand command, CancellationToken ct)
    {
        if (command.OverrideActor.HasValue && !await authorization.CanOverrideAsync(command.OverrideActor.Value, ct))
            return Result.Failure(SalesErrors.Conflict("Credit override is not authorized."));
        object[] events;
        try
        {
            // Serializable range locks protect exposure, policy and the order until confirmation is committed.
            // Tenant-wide application lock serializes confirmations across application instances.
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var connection = db.Database.GetDbConnection();
            var sqlTransaction = transaction.GetDbTransaction();
            var lockResult = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                DECLARE @result int;

                EXEC @result = sys.sp_getapplock @Resource = @Resource,
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 10000;

                SELECT
                    @result;
                """, new { Resource = $"CrateSync:Credit:{tenantId:N}" }, sqlTransaction, cancellationToken: ct));
            if (lockResult < 0)
                return Result.Failure(SalesErrors.Conflict("Credit check busy. Retry confirmation."));

            var order = await db.SalesOrders.Include(o => o.Lines).SingleOrDefaultAsync(
                o => o.Id == SalesOrderId.From(command.SalesOrderId) && o.TenantId == tenantId, ct);
            if (order is null)
                return Result.Failure(SalesErrors.OrderNotFound);
            var now = clock.GetUtcNow();
            if (command.OverrideActor.HasValue
                && (order.Status != SalesOrderStatus.Draft
                || command.ApprovedOrderUpdatedAtUtc != order.UpdatedAtUtc
                || command.ApprovedOrderTotal != order.TotalAmount
                || !string.Equals(
                command.ApprovedCurrency,
                order.Lines.FirstOrDefault()?.UnitPrice.Currency.Code,
                StringComparison.OrdinalIgnoreCase
            )))
                return Result.Failure(SalesErrors.Conflict("Credit override no longer matches a draft order. Review the latest order."));
            if (order.Status == SalesOrderStatus.Draft && order.Lines.Count > 0)
            {
                var currency = order.Lines.First().UnitPrice.Currency.Code;
                var creditLimit = await connection.QuerySingleOrDefaultAsync<decimal?>(new CommandDefinition("""
                    SELECT
                        CreditLimit
                    FROM
                        finance.CustomerCreditPolicies
                    WHERE
                        TenantId = @TenantId
                        AND CustomerId = @CustomerId
                        AND Currency = @Currency;
                    """, new
                    {
                        TenantId = tenantId,
                        order.CustomerId,
                        Currency = currency
                    }, sqlTransaction, cancellationToken: ct));
                if (creditLimit.HasValue)
                {
                    var exposure = await connection.QuerySingleAsync<decimal>(new CommandDefinition("""
                        SELECT
                            CAST(
                                COALESCE(
                                    (
                                        SELECT
                                            SUM(
                                                CASE
                                                    WHEN COALESCE(l.Total, 0) - COALESCE(cr.Total, 0) > COALESCE(p.Total, 0) THEN COALESCE(l.Total, 0) - COALESCE(cr.Total, 0) - COALESCE(p.Total, 0)
                                                    ELSE 0
                                                END
                                            )
                                        FROM
                                            finance.CustomerInvoices i
                                            OUTER APPLY (
                                                SELECT
                                                    SUM(Quantity * UnitPrice) AS Total
                                                FROM
                                                    finance.CustomerInvoiceLines
                                                WHERE
                                                    CustomerInvoiceId = i.Id
                                            ) l
                                            OUTER APPLY (
                                                SELECT
                                                    SUM(Amount) AS Total
                                                FROM
                                                    finance.CustomerPayments
                                                WHERE
                                                    CustomerInvoiceId = i.Id
                                            ) p
                                            OUTER APPLY (
                                                SELECT
                                                    SUM(Amount) AS Total
                                                FROM
                                                    finance.CustomerCreditNotes
                                                WHERE
                                                    CustomerInvoiceId = i.Id
                                            ) cr
                                        WHERE
                                            i.TenantId = @TenantId
                                            AND i.CustomerId = @CustomerId
                                            AND i.Currency = @Currency
                                            AND i.Status IN (1, 2, 3)
                                    ),
                                    0
                                ) + COALESCE(
                                    (
                                        SELECT
                                            SUM(l.Quantity * l.UnitPrice)
                                        FROM
                                            sales.SalesOrders o
                                            JOIN sales.SalesOrderLines l ON l.SalesOrderId = o.Id
                                        WHERE
                                            o.TenantId = @TenantId
                                            AND o.CustomerId = @CustomerId
                                            AND o.Id <> @OrderId
                                            AND l.Currency = @Currency
                                            AND o.Status IN (2, 3, 4, 5)
                                            AND NOT EXISTS (
                                                SELECT
                                                    1
                                                FROM
                                                    finance.CustomerInvoices i
                                                WHERE
                                                    i.TenantId = o.TenantId
                                                    AND i.SalesOrderId = o.Id
                                                    AND i.Status <> 4
                                            )
                                    ),
                                    0
                                ) AS decimal(28, 2)
                            );
                        """, new
                        {
                            TenantId = tenantId,
                            order.CustomerId,
                            Currency = currency,
                            OrderId = order.Id.Value
                        }, sqlTransaction, cancellationToken: ct));
                    if (exposure + order.TotalAmount > creditLimit.Value)
                    {
                        if (!command.OverrideActor.HasValue
                            || command.OverrideActor.Value == Guid.Empty
                            || string.IsNullOrWhiteSpace(command.OverrideReason))
                            return Result.Failure(SalesErrors.Conflict("Customer credit limit exceeded. Contact Finance or the TenantOwner before confirming this order."));
                        if (command.OverrideReason.Trim().Length > 500 || command.ApprovedOrderTotal != order.TotalAmount ||
                            !string.Equals(command.ApprovedCurrency, currency, StringComparison.OrdinalIgnoreCase))
                            return Result.Failure(SalesErrors.Conflict("Credit override no longer matches this order. Review the latest order and approve again."));
                        await connection.ExecuteAsync(new CommandDefinition("""
                            INSERT INTO
                                finance.CreditOverrideAudit (
                                    Id,
                                    TenantId,
                                    CustomerId,
                                    SalesOrderId,
                                    Currency,
                                    CreditLimit,
                                    ExposureBefore,
                                    OrderAmount,
                                    ApprovedBy,
                                    Reason,
                                    ApprovedAtUtc
                                )
                            VALUES
                                (
                                    @Id,
                                    @TenantId,
                                    @CustomerId,
                                    @OrderId,
                                    @Currency,
                                    @CreditLimit,
                                    @ExposureBefore,
                                    @OrderAmount,
                                    @ApprovedBy,
                                    @Reason,
                                    @ApprovedAtUtc
                                );
                            """, new { Id = Guid.NewGuid(), TenantId = tenantId, order.CustomerId, OrderId = order.Id.Value, Currency = currency, CreditLimit = creditLimit.Value,
                                ExposureBefore = exposure, OrderAmount = order.TotalAmount, ApprovedBy = command.OverrideActor.Value, Reason = command.OverrideReason.Trim(), ApprovedAtUtc = now }, sqlTransaction, cancellationToken: ct));
                    }
                }
            }
            order.Confirm(now);
            events = order.DomainEvents.Cast<object>().ToArray();
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            order.ClearDomainEvents();
        }
        catch (SqlException ex) when (ex.Number is 1205 or 1222)
        {
            db.ChangeTracker.Clear();
            return Result.Failure(SalesErrors.Conflict("Credit check busy. Retry confirmation."));
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql && sql.Number is 1205 or 1222)
        {
            db.ChangeTracker.Clear();
            return Result.Failure(SalesErrors.Conflict("Credit check busy. Retry confirmation."));
        }
        catch (InvalidOperationException ex)
        {
            db.ChangeTracker.Clear();
            return Result.Failure(SalesErrors.Conflict(ex.Message));
        }

        // Keep synchronous post-commit stock allocation outside the credit transaction.
        foreach (var domainEvent in events)
            await publisher.Publish(domainEvent, ct);
        return Result.Success();
    }
}
