using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Finance.Application.Credit;
using CrateSync.Platform.Finance.Domain.Receivables;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using Dapper;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Finance.Infrastructure.Read;

internal sealed class CustomerCreditService(ISqlConnectionFactory connectionFactory, FinanceDbContext db) : ICustomerCreditService
{
    private const string ExposureSql = """
        WITH
            invoiceBalances AS (
                SELECT
                    i.CustomerId,
                    i.Currency,
                    CAST(COALESCE(l.Total, 0) - COALESCE(cr.Total, 0) - COALESCE(p.Total, 0) AS decimal(28, 2)) AS Outstanding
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
                    AND i.Status IN (1, 2, 3)
            ),
            openOrders AS (
                SELECT
                    o.CustomerId,
                    l.Currency,
                    SUM(l.Quantity * l.UnitPrice) AS Amount
                FROM
                    sales.SalesOrders o
                    JOIN sales.SalesOrderLines l ON l.SalesOrderId = o.Id
                WHERE
                    o.TenantId = @TenantId
                    AND o.Id <> @ExcludedOrderId
                    AND (
                        o.Status IN (2, 3, 4)
                        OR (
                            o.Status = 5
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
                        )
                    )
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
                GROUP BY
                    o.CustomerId,
                    l.Currency
            ),
            balances AS (
                SELECT
                    CustomerId,
                    Currency,
                    SUM(
                        CASE
                            WHEN Outstanding > 0 THEN Outstanding
                            ELSE 0
                        END
                    ) AS Amount
                FROM
                    invoiceBalances
                GROUP BY
                    CustomerId,
                    Currency
            ),
            exposureKeys AS (
                SELECT
                    CustomerId,
                    Currency
                FROM
                    balances
                UNION
                SELECT
                    CustomerId,
                    Currency
                FROM
                    openOrders
                UNION
                SELECT
                    CustomerId,
                    Currency
                FROM
                    finance.CustomerCreditPolicies
                WHERE
                    TenantId = @TenantId
            )
        SELECT
            k.CustomerId,
            k.Currency,
            p.CreditLimit,
            CAST(COALESCE(b.Amount, 0) AS decimal(28, 2)) AS OutstandingInvoices,
            CAST(COALESCE(o.Amount, 0) AS decimal(28, 2)) AS OpenOrders
        FROM
            exposureKeys k
            LEFT JOIN balances b ON b.CustomerId = k.CustomerId
            AND b.Currency = k.Currency
            LEFT JOIN openOrders o ON o.CustomerId = k.CustomerId
            AND o.Currency = k.Currency
            LEFT JOIN finance.CustomerCreditPolicies p ON p.TenantId = @TenantId
            AND p.CustomerId = k.CustomerId
            AND p.Currency = k.Currency
        WHERE
            (
                @CustomerId IS NULL
                OR k.CustomerId = @CustomerId
            )
            AND (
                @Currency IS NULL
                OR k.Currency = @Currency
            )
        ORDER BY
            k.CustomerId,
            k.Currency;
        """;

    public async Task<CreditExposure> ExposureAsync(Guid tenantId, Guid customerId, string currency, Guid excludedOrderId, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(ct);
        return await connection.QuerySingleOrDefaultAsync<CreditExposure>(new CommandDefinition(ExposureSql,
            new
            {
                TenantId = tenantId,
                CustomerId = customerId,
                Currency = currency,
                ExcludedOrderId = excludedOrderId
            }, cancellationToken: ct))
            ?? new CreditExposure(customerId, currency, null, 0, 0);
    }

    public async Task<CreditReport> ReportAsync(Guid tenantId, DateTimeOffset now, CancellationToken ct)
    {
        const string sql = """
            SELECT
                CustomerId,
                Currency,
                CreditLimit,
                PaymentTermsDays
            FROM
                finance.CustomerCreditPolicies
            WHERE
                TenantId = @TenantId;
            """ + ExposureSql + """
            SELECT
                i.Id AS InvoiceId,
                i.CustomerId,
                COALESCE(c.Name, CONVERT(nvarchar(36), i.CustomerId)) AS CustomerName,
                i.InvoiceNumber,
                i.Currency,
                i.InvoiceDateUtc,
                i.DueAtUtc,
                CAST(COALESCE(l.Total, 0) - COALESCE(cr.Total, 0) - COALESCE(p.Total, 0) AS decimal(28, 2)) AS Outstanding,
                CASE
                    WHEN i.DueAtUtc IS NULL THEN NULL
                    ELSE CAST(CEILING(DATEDIFF_BIG(second, i.DueAtUtc, @Now) / 86400.0) AS int)
                END AS DaysOverdue
            FROM
                finance.CustomerInvoices i
                LEFT JOIN partners.Customers c ON c.Id = i.CustomerId
                AND c.TenantId = i.TenantId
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
                AND i.Status IN (1, 2, 3)
                AND COALESCE(l.Total, 0) - COALESCE(cr.Total, 0) > COALESCE(p.Total, 0)
            ORDER BY
                i.DueAtUtc,
                i.InvoiceDateUtc,
                i.Id;

            SELECT
                a.Id,
                a.CustomerId,
                a.SalesOrderId,
                COALESCE(o.OrderNumber, CONVERT(nvarchar(36), a.SalesOrderId)) AS OrderNumber,
                a.Currency,
                a.CreditLimit,
                a.ExposureBefore,
                a.OrderAmount,
                a.ApprovedBy,
                a.Reason,
                a.ApprovedAtUtc
            FROM
                finance.CreditOverrideAudit a
                LEFT JOIN sales.SalesOrders o ON o.Id = a.SalesOrderId
                AND o.TenantId = a.TenantId
            WHERE
                a.TenantId = @TenantId
            ORDER BY
                a.ApprovedAtUtc DESC,
                a.Id;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(ct);
        using var result = await connection.QueryMultipleAsync(new CommandDefinition(sql,
            new
            {
                TenantId = tenantId,
                Now = now,
                CustomerId = (Guid?)null,
                Currency = (string?)null,
                ExcludedOrderId = Guid.Empty
            }, cancellationToken: ct));
        var policies = (await result.ReadAsync<CreditPolicy>()).AsList();
        var exposure = (await result.ReadAsync<CreditExposure>()).AsList();
        var invoices = (await result.ReadAsync<AgedInvoice>()).AsList();
        var overrides = (await result.ReadAsync<CreditOverrideAuditRow>()).AsList();
        return new(policies, exposure, invoices, overrides);
    }

    public Task<int?> GetTermsAsync(Guid tenantId, Guid customerId, string currency, CancellationToken ct) =>
        db.Set<CustomerCreditPolicy>().AsNoTracking()
            .Where(p => p.TenantId == tenantId && p.CustomerId == customerId && p.Currency == currency)
            .Select(p => (int?)p.PaymentTermsDays).SingleOrDefaultAsync(ct);

    public async Task<bool> SetAsync(Guid tenantId, SetCreditPolicyCommand command, DateTimeOffset now, CancellationToken ct)
    {
        await using var connection = await connectionFactory.OpenConnectionAsync(ct);
        var exists = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            "SELECT COUNT(*) FROM partners.Customers WHERE TenantId=@TenantId AND Id=@CustomerId",
            new { TenantId = tenantId, command.CustomerId }, cancellationToken: ct));
        if (exists == 0)
            return false;
        var policies = db.Set<CustomerCreditPolicy>();
        var policy = await policies
            .SingleOrDefaultAsync(
            p => p.TenantId == tenantId
            && p.CustomerId == command.CustomerId
            && p.Currency == command.Currency,
            ct
        );
        if (policy is null)
            policies.Add(new CustomerCreditPolicy(
                tenantId,
                command.CustomerId,
                command.Currency,
                command.CreditLimit,
                command.PaymentTermsDays,
                now,
                command.Actor
            ));
        else policy.Update(command.CreditLimit, command.PaymentTermsDays, now, command.Actor);
        await db.SaveChangesAsync(ct);
        return true;
    }
}
