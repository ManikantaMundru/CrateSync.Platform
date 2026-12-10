using System.Data;
using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.Finance.Application.Receivables.IssueCreditNote;
using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Domain.Receivables;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace CrateSync.Platform.Finance.Infrastructure.Repositories;

internal sealed class CreditNoteService(FinanceDbContext db, TimeProvider clock) : ICreditNoteService
{
    private static Result<Guid> Conflict(string message) => Result<Guid>.Failure(new Error("Finance.InvalidCreditNote", message, ErrorType.Conflict));
    private sealed record SaleLine(
        Guid WarehouseId,
        Guid ProductVarietyId,
        string OriginCountry,
        Guid BatchId,
        int Quantity,
        decimal UnitPrice,
        string Currency
    );
    private sealed record Balance(Guid Id, int OnHand, int Reserved);
    public async Task<Result<Guid>> IssueAsync(Guid tenantId, IssueCreditNoteCommand command, CancellationToken ct)
    {
        if (tenantId == Guid.Empty || command.InvoiceId == Guid.Empty || command.SalesOrderLineId == Guid.Empty || command.Actor == Guid.Empty)
            return Conflict("Invoice, original order line and authenticated actor are required.");
        try
        {
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var conn = db.Database.GetDbConnection();
            var sqlTx = tx.GetDbTransaction();
            var locked = await conn.ExecuteScalarAsync<int>(new CommandDefinition("""
                DECLARE @result int;

                EXEC @result = sys.sp_getapplock @Resource = @Resource,
                @LockMode = 'Exclusive',
                @LockOwner = 'Transaction',
                @LockTimeout = 10000;

                SELECT
                    @result;
                """, new { Resource = $"CrateSync:Credit:{tenantId:N}" }, sqlTx, cancellationToken: ct));
            if (locked < 0)
                return Conflict("Credit note processing busy. Retry.");
            var invoice = await db.CustomerInvoices.Include(x => x.Lines).Include(x => x.Payments).Include(x => x.CreditNotes).Include(x => x.Refunds)
                .SingleOrDefaultAsync(x => x.Id == CustomerInvoiceId.From(command.InvoiceId) && x.TenantId == tenantId, ct);
            if (invoice is null)
                return Result<Guid>.Failure(new Error(
                    "Finance.CustomerInvoiceNotFound",
                    "Customer invoice was not found.",
                    ErrorType.NotFound
                ));
            var sale = await conn.QuerySingleOrDefaultAsync<SaleLine>(new CommandDefinition("""
                SELECT
                    o.WarehouseId,
                    l.ProductVarietyId,
                    l.OriginCountry,
                    l.BatchId,
                    l.Quantity,
                    l.UnitPrice,
                    l.Currency
                FROM
                    sales.SalesOrders o
                    JOIN sales.SalesOrderLines l ON l.SalesOrderId = o.Id
                WHERE
                    o.TenantId = @TenantId
                    AND o.Id = @OrderId
                    AND o.CustomerId = @CustomerId
                    AND o.Status = 5
                    AND l.Id = @LineId;
                """, new
                {
                    TenantId = tenantId,
                    OrderId = invoice.SalesOrderId,
                    invoice.CustomerId,
                    LineId = command.SalesOrderLineId
                }, sqlTx, cancellationToken: ct));
            if (sale is null || !string.Equals(sale.Currency, invoice.Currency.Code, StringComparison.OrdinalIgnoreCase))
                return Conflict("Credit must reference a fulfilled line of the original sale in the invoice currency.");
            var originalTotal = await conn.QuerySingleAsync<decimal>(new CommandDefinition("""
                SELECT
                    CAST(COALESCE(SUM(Quantity * UnitPrice), 0) AS decimal(28, 2))
                FROM
                    sales.SalesOrderLines
                WHERE
                    SalesOrderId = @OrderId;
                """, new { OrderId = invoice.SalesOrderId }, sqlTx, cancellationToken: ct));
            if (originalTotal != invoice.TotalAmount)
                return Conflict("Original sale and invoice totals differ. Reconcile before issuing credit.");
            if (command.ReturnedQuantity > 0 && command.Amount > command.ReturnedQuantity * sale.UnitPrice)
                return Conflict("Credit exceeds the original selling value of returned packages.");
            var now = clock.GetUtcNow();
            if (string.IsNullOrWhiteSpace(command.Reference) ||
                invoice.CreditNotes.Any(note => string.Equals(note.Reference, command.Reference.Trim(), StringComparison.OrdinalIgnoreCase)))
                return Conflict("A unique credit note reference is required for this invoice.");

            var settings = await FinanceSettingsService.ReadAsync(conn, sqlTx, tenantId, ct);
            var documentNumber = settings.SequentialCreditNotes
                ? await DocumentNumberAllocator.NextAsync(conn, sqlTx, tenantId, "CreditNote",
                    settings.CreditNotePrefix, settings.NumberFormat, now, ct)
                : null;

            var note = new CustomerCreditNote(
                command.SalesOrderLineId,
                command.ReturnedQuantity,
                command.Amount,
                command.Reason,
                command.Reference,
                command.Actor,
                now,
                command.RestockedQuantity,
                documentNumber
            );
            invoice.IssueCreditNote(note, sale.Quantity, sale.Quantity * sale.UnitPrice);
            if (note.RestockedQuantity > 0)
            {
                if (sale.BatchId == Guid.Empty)
                    return Conflict("Unclassified original batches cannot be restocked.");
                var balance = await conn.QuerySingleOrDefaultAsync<Balance>(new CommandDefinition("""
                    SELECT
                        b.Id,
                        b.OnHand,
                        b.Reserved
                    FROM
                        inventory.InventoryBalances b
                    WITH
                        (UPDLOCK, HOLDLOCK)
                        JOIN inventory.StockReservations r ON r.InventoryBalanceId = b.Id
                        AND r.SalesOrderId = @OrderId
                        AND r.Status = 3
                        AND r.Quantity = @SoldQuantity
                    WHERE
                        b.TenantId = @TenantId
                        AND b.WarehouseId = @WarehouseId
                        AND b.ProductVarietyId = @ProductVarietyId
                        AND b.OriginCountry = @OriginCountry
                        AND b.BatchId = @BatchId;
                    """, new
                    {
                        TenantId = tenantId,
                        OrderId = invoice.SalesOrderId,
                        SoldQuantity = sale.Quantity,
                        sale.WarehouseId,
                        sale.ProductVarietyId,
                        sale.OriginCountry,
                        sale.BatchId
                    }, sqlTx, cancellationToken: ct));
                if (balance is null)
                    return Conflict("Original dispatched stock balance could not be verified.");
                var onHand = checked(balance.OnHand + note.RestockedQuantity);
                await conn.ExecuteAsync(new CommandDefinition("""
                    UPDATE inventory.InventoryBalances
                    SET
                        OnHand = @OnHand,
                        UpdatedAtUtc = @Now
                    WHERE
                        Id = @BalanceId
                        AND TenantId = @TenantId;

                    INSERT INTO
                        inventory.StockMovements (
                            Id,
                            InventoryBalanceId,
                            Type,
                            OnHandChange,
                            ReservedChange,
                            OnHandAfter,
                            ReservedAfter,
                            ReferenceType,
                            ReferenceId,
                            Reason,
                            OccurredAtUtc
                        )
                    VALUES
                        (
                            @MovementId,
                            @BalanceId,
                            5,
                            @Quantity,
                            0,
                            @OnHand,
                            @Reserved,
                            'CustomerReturn',
                            @NoteId,
                            'Inspected saleable customer return',
                            @Now
                        );
                    """, new
                    {
                        OnHand = onHand,
                        Now = now,
                        BalanceId = balance.Id,
                        TenantId = tenantId,
                        MovementId = Guid.NewGuid(),
                        Quantity = note.RestockedQuantity,
                        balance.Reserved,
                        NoteId = note.Id
                    }, sqlTx, cancellationToken: ct));
            }
            db.Entry(invoice).Property(entity => entity.UpdatedAtUtc).IsModified = true;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return Result<Guid>.Success(note.Id);
        }
        catch (InvalidOperationException ex)
        {
            db.ChangeTracker.Clear();
            return Conflict(ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return Conflict("Invoice changed. Refresh and retry.");
        }
        catch (SqlException ex) when (ex.Number is 1205 or 1222 or 2601 or 2627)
        {
            db.ChangeTracker.Clear();
            return Conflict("Credit note conflict. Refresh and retry.");
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException sql
            && sql.Number is 1205 or 1222 or 2601 or 2627)
        {
            db.ChangeTracker.Clear();
            return Conflict("Credit note conflict. Refresh and retry.");
        }
    }
}
