using CrateSync.Platform.Finance.Application.Abstractions;
using CrateSync.Platform.Finance.Domain.Receivables;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Finance.Infrastructure.Persistence;

internal sealed class FinanceUnitOfWork(
    FinanceDbContext dbContext)
    : IFinanceUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        dbContext.ChangeTracker.DetectChanges();
        var addedPayments = dbContext.ChangeTracker.Entries<CustomerPayment>()
            .Where(entry => entry.State == EntityState.Added)
            .Select(entry => entry.Property("CustomerInvoiceId").CurrentValue)
            .Concat(dbContext.ChangeTracker.Entries<CustomerRefund>()
                .Where(entry => entry.State == EntityState.Added)
                .Select(entry => entry.Property("CustomerInvoiceId").CurrentValue))
            .ToHashSet();

        foreach (var invoice in dbContext.ChangeTracker.Entries<CustomerInvoice>())
        {
            if (invoice.State != EntityState.Added && addedPayments.Contains(invoice.Entity.Id))
                invoice.Property(entity => entity.UpdatedAtUtc).IsModified = true;
        }

        return dbContext.SaveChangesAsync(cancellationToken);
    }
}
