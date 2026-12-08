using CrateSync.Platform.BuildingBlocks.Application.Persistence;
using CrateSync.Platform.Finance.Application.Receivables.Documents;
using CrateSync.Platform.Finance.Contracts;
using Dapper;

namespace CrateSync.Platform.Finance.Infrastructure.Read;

internal sealed class SalesInvoiceProvider(
    ISqlConnectionFactory connectionFactory,
    IInvoiceDocumentService documents,
    IInvoicePdfRenderer renderer) : ISalesInvoiceProvider
{
    public bool IsPdfConfigured => renderer.IsConfigured;

    public async Task<SalesInvoiceSummary?> GetAsync(
        Guid tenantId,
        Guid salesOrderId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                i.Id AS InvoiceId,
                i.SalesOrderId,
                i.InvoiceNumber,
                i.Currency,
                CASE i.Status
                    WHEN 1 THEN 'Pending'
                    WHEN 2 THEN 'Partial'
                    WHEN 3 THEN 'Paid'
                    WHEN 4 THEN 'Void'
                    ELSE 'Unknown'
                END AS Status,
                CAST(COALESCE(lines.Total, 0) AS decimal(28, 2)) AS TotalAmount,
                CAST(COALESCE(payments.Total, 0) AS decimal(28, 2)) AS AmountPaid,
                CAST(COALESCE(credits.Total, 0) AS decimal(28, 2)) AS CreditedAmount,
                CAST(CASE
                    WHEN i.Status = 4 OR balance.Amount < 0 THEN 0
                    ELSE balance.Amount
                END AS decimal(28, 2)) AS OutstandingAmount,
                i.InvoiceDateUtc,
                i.DueAtUtc
            FROM finance.CustomerInvoices i
            OUTER APPLY (
                SELECT SUM(Quantity * UnitPrice) AS Total
                FROM finance.CustomerInvoiceLines
                WHERE CustomerInvoiceId = i.Id
            ) lines
            OUTER APPLY (
                SELECT SUM(Amount) AS Total
                FROM finance.CustomerPayments
                WHERE CustomerInvoiceId = i.Id
            ) payments
            OUTER APPLY (
                SELECT SUM(Amount) AS Total
                FROM finance.CustomerCreditNotes
                WHERE CustomerInvoiceId = i.Id
            ) credits
            CROSS APPLY (
                SELECT COALESCE(lines.Total, 0) - COALESCE(payments.Total, 0)
                    - COALESCE(credits.Total, 0) AS Amount
            ) balance
            WHERE i.TenantId = @TenantId AND i.SalesOrderId = @SalesOrderId;
            """;

        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        return await connection.QuerySingleOrDefaultAsync<SalesInvoiceSummary>(
            new CommandDefinition(sql, new { TenantId = tenantId, SalesOrderId = salesOrderId },
                cancellationToken: cancellationToken));
    }

    public async Task<IReadOnlyList<SalesCustomerPayment>> GetPaymentsAsync(
        Guid tenantId, Guid salesOrderId, CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT p.Id, p.Amount, p.Reference, p.PaidAtUtc, p.Method,
                p.RecordedBy, p.RecordedAtUtc
            FROM finance.CustomerPayments p
            INNER JOIN finance.CustomerInvoices i ON i.Id = p.CustomerInvoiceId
            WHERE i.TenantId = @TenantId AND i.SalesOrderId = @SalesOrderId
            ORDER BY p.PaidAtUtc DESC, p.Id;
            """;
        await using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var payments = await connection.QueryAsync<SalesCustomerPayment>(new CommandDefinition(
            sql, new { TenantId = tenantId, SalesOrderId = salesOrderId },
            cancellationToken: cancellationToken));
        return payments.ToArray();
    }

    public async Task<SalesInvoicePdf?> GetPdfAsync(
        Guid tenantId,
        Guid salesOrderId,
        CancellationToken cancellationToken = default)
    {
        var invoice = await GetAsync(tenantId, salesOrderId, cancellationToken);
        if (invoice is null)
            return null;

        var document = await documents.GetAsync(tenantId, invoice.InvoiceId, cancellationToken);
        if (document is null)
            return null;

        var safeNumber = new string(document.InvoiceNumber.Select(character =>
            char.IsAsciiLetterOrDigit(character) || character == '-' ? character : '_').ToArray());

        return new SalesInvoicePdf($"{safeNumber}.pdf", renderer.Render(document));
    }
}
