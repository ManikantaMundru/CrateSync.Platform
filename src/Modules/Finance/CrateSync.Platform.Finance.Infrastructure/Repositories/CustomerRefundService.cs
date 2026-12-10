using CrateSync.Platform.BuildingBlocks.Application.Common;
using CrateSync.Platform.Finance.Application.Receivables.RecordCustomerRefund;
using CrateSync.Platform.Finance.Domain.Common;
using CrateSync.Platform.Finance.Infrastructure.Persistence;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Finance.Infrastructure.Repositories;

internal sealed class CustomerRefundService(FinanceDbContext db, TimeProvider clock) : ICustomerRefundService
{
    private static Result<Guid> Conflict(string message) =>
        Result<Guid>.Failure(new Error("Finance.InvalidCustomerRefund", message, ErrorType.Conflict));

    public async Task<Result<Guid>> RecordAsync(Guid tenantId, RecordCustomerRefundCommand request, CancellationToken cancellationToken)
    {
        try
        {
            var invoice = await db.CustomerInvoices.Include(x => x.Lines).Include(x => x.Payments)
                .Include(x => x.CreditNotes).Include(x => x.Refunds)
                .SingleOrDefaultAsync(x => x.TenantId == tenantId && x.Id == CustomerInvoiceId.From(request.InvoiceId),
                    cancellationToken);
            if (invoice is null)
                return Result<Guid>.Failure(new Error("Finance.CustomerInvoiceNotFound",
                    "Customer invoice was not found.", ErrorType.NotFound));

            var now = clock.GetUtcNow();
            var refund = invoice.RecordRefund(request.Amount, request.Reference, request.Method,
                request.Notes, request.Actor, request.RefundedAtUtc ?? now, now);

            // Force the rowversion check even when timestamps happen to coincide.
            db.Entry(invoice).Property(entity => entity.UpdatedAtUtc).IsModified = true;
            await db.SaveChangesAsync(cancellationToken);
            return Result<Guid>.Success(refund.Id);
        }
        catch (InvalidOperationException exception)
        {
            db.ChangeTracker.Clear();
            return Conflict(exception.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return Conflict("Invoice changed. Refresh and retry.");
        }
        catch (DbUpdateException exception) when (exception.InnerException is SqlException sql &&
            sql.Number is 1205 or 1222 or 2601 or 2627)
        {
            db.ChangeTracker.Clear();
            return Conflict("Refund conflict. Refresh and retry.");
        }
    }
}
