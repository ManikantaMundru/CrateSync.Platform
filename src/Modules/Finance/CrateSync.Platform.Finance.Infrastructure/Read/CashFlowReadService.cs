using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Finance.Application.CashFlow;
using Dapper;

namespace CrateSync.Platform.Finance.Infrastructure.Read;

internal sealed class CashFlowReadService(ISqlConnectionFactory connectionFactory) : ICashFlowReadService
{
    public async Task<CashFlowResponse> SearchAsync(Guid tenantId, SearchCashFlowQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SET
            NOCOUNT ON;

            SELECT
                t.*
            INTO
                #CashFlow
            FROM
                (
                    SELECT
                        p.Id AS PaymentId,
                        CAST('Receipt' AS varchar(7)) AS Direction,
                        i.Id AS InvoiceId,
                        i.InvoiceNumber,
                        i.CustomerId AS PartnerId,
                        COALESCE(c.Name, CONVERT(nvarchar(36), i.CustomerId)) AS PartnerName,
                        i.SalesOrderId AS RelatedId,
                        p.PaidAtUtc,
                        p.Amount,
                        p.Currency,
                        p.Reference,
                        p.Method,
                        p.Notes,
                        CAST('Customer receipt' AS varchar(20)) AS Category,
                        CASE
                            WHEN i.Status IN (1, 2, 3)
                            AND p.Amount > 0
                            AND p.Currency = i.Currency THEN 1
                            ELSE 0
                        END AS IsValid
                    FROM
                        finance.CustomerPayments p
                        JOIN finance.CustomerInvoices i ON i.Id = p.CustomerInvoiceId
                        AND i.TenantId = @TenantId
                        LEFT JOIN partners.Customers c ON c.Id = i.CustomerId
                        AND c.TenantId = i.TenantId
                    WHERE
                        p.PaidAtUtc >= @FromUtc
                        AND p.PaidAtUtc < @ToUtc
                    UNION ALL
                    SELECT
                        p.Id,
                        'Payment',
                        i.Id,
                        i.InvoiceNumber,
                        i.SupplierId,
                        COALESCE(s.Name, CONVERT(nvarchar(36), i.SupplierId)),
                        i.ShipmentId,
                        p.PaidAtUtc,
                        p.Amount,
                        p.Currency,
                        p.Reference,
                        p.Method,
                        p.Notes,
                        'Supplier payment',
                        CASE
                            WHEN i.Status IN (1, 2, 3)
                            AND p.Amount > 0
                            AND p.Currency = i.Currency THEN 1
                            ELSE 0
                        END
                    FROM
                        finance.SupplierPayments p
                        JOIN finance.SupplierInvoices i ON i.Id = p.SupplierInvoiceId
                        AND i.TenantId = @TenantId
                        LEFT JOIN partners.Suppliers s ON s.Id = i.SupplierId
                        AND s.TenantId = i.TenantId
                    WHERE
                        p.PaidAtUtc >= @FromUtc
                        AND p.PaidAtUtc < @ToUtc
                    UNION ALL
                    SELECT
                        r.Id,
                        'Payment',
                        i.Id,
                        i.InvoiceNumber,
                        i.CustomerId,
                        COALESCE(c.Name, CONVERT(nvarchar(36), i.CustomerId)),
                        i.SalesOrderId,
                        r.RefundedAtUtc,
                        r.Amount,
                        r.Currency,
                        r.Reference,
                        r.Method,
                        r.Notes,
                        'Customer refund',
                        CASE WHEN i.Status IN (1, 2, 3)
                            AND r.Amount > 0 AND r.Currency = i.Currency THEN 1 ELSE 0 END
                    FROM finance.CustomerRefunds r
                    JOIN finance.CustomerInvoices i ON i.Id = r.CustomerInvoiceId
                        AND i.TenantId = @TenantId
                    LEFT JOIN partners.Customers c ON c.Id = i.CustomerId
                        AND c.TenantId = i.TenantId
                    WHERE r.RefundedAtUtc >= @FromUtc AND r.RefundedAtUtc < @ToUtc
                ) t
            WHERE
                (
                    @Currency IS NULL
                    OR t.Currency = @Currency
                )
                AND (
                    @Direction IS NULL
                    OR t.Direction = @Direction
                )
                AND (
                    @Search IS NULL
                    OR CHARINDEX(@Search, t.InvoiceNumber) > 0
                    OR CHARINDEX(@Search, t.PartnerName) > 0
                    OR CHARINDEX(@Search, t.Reference) > 0
                );

            SELECT
                Currency,
                CAST(
                    SUM(
                        CASE
                            WHEN Direction = 'Receipt' THEN Amount
                            ELSE 0
                        END
                    ) AS decimal(28, 2)
                ) AS Received,
                CAST(
                    SUM(
                        CASE
                            WHEN Direction = 'Payment' THEN Amount
                            ELSE 0
                        END
                    ) AS decimal(28, 2)
                ) AS Paid,
                SUM(
                    CASE
                        WHEN Direction = 'Receipt' THEN 1
                        ELSE 0
                    END
                ) AS ReceiptCount,
                SUM(
                    CASE
                        WHEN Direction = 'Payment' THEN 1
                        ELSE 0
                    END
                ) AS PaymentCount
            FROM
                #CashFlow
            WHERE
                IsValid = 1
            GROUP BY
                Currency
            ORDER BY
                Currency;

            SELECT
                Currency,
                TODATETIMEOFFSET(CAST(CONVERT(date, SWITCHOFFSET(PaidAtUtc, '+00:00')) AS datetime2), '+00:00') AS DayUtc,
                CAST(
                    SUM(
                        CASE
                            WHEN Direction = 'Receipt' THEN Amount
                            ELSE 0
                        END
                    ) AS decimal(28, 2)
                ) AS Received,
                CAST(
                    SUM(
                        CASE
                            WHEN Direction = 'Payment' THEN Amount
                            ELSE 0
                        END
                    ) AS decimal(28, 2)
                ) AS Paid
            FROM
                #CashFlow
            WHERE
                IsValid = 1
            GROUP BY
                Currency,
                CONVERT(date, SWITCHOFFSET(PaidAtUtc, '+00:00'))
            ORDER BY
                DayUtc,
                Currency;

            SELECT
                PaymentId,
                Direction,
                InvoiceId,
                InvoiceNumber,
                PartnerId,
                PartnerName,
                RelatedId,
                PaidAtUtc,
                Amount,
                Currency,
                Reference,
                Method,
                Notes
            FROM
                #CashFlow
            WHERE
                IsValid = 1
            ORDER BY
                PaidAtUtc DESC,
                Direction,
                PaymentId
            OFFSET
                @Offset ROWS
            FETCH NEXT
                @PageSize ROWS ONLY;

            SELECT
                COUNT(*)
            FROM
                #CashFlow
            WHERE
                IsValid = 1;

            SELECT
                COUNT(*)
            FROM
                #CashFlow
            WHERE
                IsValid = 0;

            SELECT Currency, Category, COALESCE(NULLIF(Method, ''), 'Not recorded') AS Method,
                CAST(SUM(Amount) AS decimal(28,2)) AS Amount, COUNT(*) AS Count
            FROM #CashFlow WHERE IsValid = 1
            GROUP BY Currency, Category, COALESCE(NULLIF(Method, ''), 'Not recorded')
            ORDER BY Currency, Category, Method;

            DROP TABLE #CashFlow;
            """;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        using var result = await connection.QueryMultipleAsync(new CommandDefinition(sql, new
        {
            TenantId = tenantId, query.FromUtc, query.ToUtc, query.Currency, query.Direction, query.Search,
            Offset = ((long)query.Page - 1) * query.PageSize, query.PageSize
        }, cancellationToken: cancellationToken));
        var summaries = (await result.ReadAsync<CashFlowCurrencySummary>()).AsList();
        var days = (await result.ReadAsync<CashFlowDay>()).AsList();
        var transactions = (await result.ReadAsync<CashFlowTransaction>()).AsList();
        var total = await result.ReadSingleAsync<int>();
        var excluded = await result.ReadSingleAsync<int>();
        var breakdowns = (await result.ReadAsync<CashFlowBreakdown>()).AsList();
        return new(summaries, days, transactions, total, query.Page, query.PageSize, excluded, breakdowns);
    }
}
