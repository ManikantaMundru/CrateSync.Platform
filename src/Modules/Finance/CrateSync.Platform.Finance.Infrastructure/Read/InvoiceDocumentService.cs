using System.Data;
using System.Text.Json;
using CrateSync.Platform.Finance.Application.Abstractions;
using CrateSync.Platform.Finance.Application.Receivables.Documents;
using CrateSync.Platform.Finance.Application.Settings;
using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CrateSync.Platform.Finance.Infrastructure.Read;

internal sealed class InvoiceDocumentService(
    FinanceDbContext db,
    ICustomerInvoiceRepository repository,
    TimeProvider clock) : IInvoiceDocumentService
{
    public async Task<InvoiceDocument?> GetAsync(Guid tenantId, Guid invoiceId, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.RepeatableRead, cancellationToken);
        var invoice = await repository.GetByIdAsync(
            CustomerInvoiceId.From(invoiceId), tenantId, cancellationToken);
        if (invoice is null)
            return null;

        var connection = db.Database.GetDbConnection();
        var sqlTransaction = transaction.GetDbTransaction();
        var legacy = invoice.DocumentSnapshotJson is null;
        var snapshot = legacy
            ? await InvoiceSnapshotReader.ReadAsync(connection, sqlTransaction, invoice,
                FinanceSettingsData.Default, cancellationToken)
            : JsonSerializer.Deserialize<InvoiceDocumentSnapshot>(invoice.DocumentSnapshotJson!)
                ?? throw new InvalidOperationException("Invoice document snapshot is invalid.");

        if (snapshot.Version != 1)
            throw new InvalidOperationException("Unsupported invoice document snapshot version.");

        var orderReference = await connection.QuerySingleOrDefaultAsync<string>(
            new CommandDefinition("""
                SELECT OrderNumber FROM sales.SalesOrders
                WHERE TenantId = @TenantId AND Id = @SalesOrderId;
                """, new { invoice.TenantId, invoice.SalesOrderId }, sqlTransaction,
                cancellationToken: cancellationToken));

        var document = new InvoiceDocument(invoice.InvoiceNumber, invoice.InvoiceDateUtc,
            invoice.DueAtUtc, orderReference ?? invoice.SalesOrderId.ToString("D"),
            invoice.Currency.Code, invoice.Status.ToString(), invoice.TotalAmount,
            invoice.CreditedAmount, invoice.AmountPaid,
            invoice.Status == InvoiceStatus.Void ? 0 : invoice.OutstandingAmount,
            invoice.RefundLiability, legacy, clock.GetUtcNow(), snapshot, invoice.AmountRefunded);

        await transaction.CommitAsync(cancellationToken);
        return document;
    }
}
