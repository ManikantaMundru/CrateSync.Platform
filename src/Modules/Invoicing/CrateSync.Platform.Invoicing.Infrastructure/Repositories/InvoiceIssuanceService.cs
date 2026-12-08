using System.Data.Common;
using CrateSync.Platform.Invoicing.Contracts;
using CrateSync.Platform.Invoicing.Domain.Invoices;
using CrateSync.Platform.Invoicing.Domain.Numbering;
using CrateSync.Platform.Invoicing.Infrastructure.Persistence;
using Dapper;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CrateSync.Platform.Invoicing.Infrastructure.Repositories;

internal sealed class InvoiceIssuanceService(InvoicingDbContext db, TimeProvider clock) : IInvoiceIssuanceService
{
    public async Task<IssuedInvoice?> FindAsync(Guid tenantId, Guid salesOrderId, CancellationToken cancellationToken)
    {
        var invoice = await FindEntityAsync(tenantId, salesOrderId, cancellationToken);
        return invoice is null ? null : Map(invoice);
    }

    public async Task<IssuedInvoice> IssueAsync(IssueInvoiceRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var connection = db.Database.GetDbConnection();
        var sqlTransaction = transaction.GetDbTransaction();

        var lockResult = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = @Resource,
                @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
            SELECT @result;
            """, new { Resource = $"CrateSync:Invoice:{request.TenantId:N}" },
            sqlTransaction, cancellationToken: cancellationToken));
        if (lockResult < 0)
            throw new InvalidOperationException("Invoice issuance is busy. Retry.");

        var existing = await FindEntityAsync(request.TenantId, request.SalesOrderId, cancellationToken);
        if (existing is not null)
        {
            await transaction.CommitAsync(cancellationToken);
            return Map(existing);
        }

        var number = request.Sequential
            ? await NextNumberAsync(connection, sqlTransaction, request, clock.GetUtcNow(), cancellationToken)
            : $"INV-{request.SalesOrderId:N}";

        var invoice = CustomerInvoice.Issue(request.TenantId, request.CustomerId, request.SalesOrderId,
            number, request.Currency, request.InvoiceDateUtc, request.DueAtUtc,
            request.Lines.Select(line => new InvoiceLineData(Guid.NewGuid(), line.ProductVarietyId,
                line.Quantity, line.PackSize, line.UnitPrice)), request.SnapshotJson);

        db.CustomerInvoices.Add(invoice);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return Map(invoice);
    }

    private Task<CustomerInvoice?> FindEntityAsync(Guid tenantId, Guid orderId, CancellationToken cancellationToken) =>
        db.CustomerInvoices.AsNoTracking().Include(invoice => invoice.Lines)
            .SingleOrDefaultAsync(invoice => invoice.TenantId == tenantId && invoice.SalesOrderId == orderId,
                cancellationToken);

    private static IssuedInvoice Map(CustomerInvoice invoice) =>
        new(invoice.Id.Value, invoice.TenantId, invoice.CustomerId, invoice.SalesOrderId,
            invoice.InvoiceNumber, invoice.Currency, invoice.IssuedAtUtc, invoice.DueAtUtc,
            invoice.DocumentSnapshotJson, invoice.Lines.Select(line => new IssuedInvoiceLine(
                line.Id, line.ProductVarietyId, line.Quantity, line.PackSize, line.UnitPrice)).ToArray());

    private static async Task<string> NextNumberAsync(DbConnection connection, DbTransaction transaction,
        IssueInvoiceRequest request, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var parameters = new { request.TenantId };
        for (var attempt = 0; attempt < 1000; attempt++)
        {
            var number = await connection.QuerySingleOrDefaultAsync<long?>(new CommandDefinition("""
                UPDATE invoicing.InvoiceSequences WITH (UPDLOCK, HOLDLOCK)
                SET LastNumber = LastNumber + 1
                OUTPUT INSERTED.LastNumber
                WHERE TenantId = @TenantId;
                """, parameters, transaction, cancellationToken: cancellationToken));

            if (!number.HasValue)
            {
                await connection.ExecuteAsync(new CommandDefinition("""
                    INSERT INTO invoicing.InvoiceSequences (TenantId, LastNumber)
                    VALUES (@TenantId, 1);
                    """, parameters, transaction, cancellationToken: cancellationToken));
                number = 1;
            }

            var candidate = InvoiceSequence.Format(request.Prefix, request.NumberFormat, now, number.Value);
            var count = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
                SELECT COUNT(*) FROM invoicing.CustomerInvoices
                WHERE TenantId = @TenantId AND InvoiceNumber = @Candidate;
                """, new { request.TenantId, Candidate = candidate }, transaction,
                cancellationToken: cancellationToken));
            if (count == 0)
                return candidate;
        }

        throw new InvalidOperationException("Unable to allocate an unused invoice number.");
    }
}
