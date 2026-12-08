using CrateSync.Platform.Invoicing.Application.Abstractions;

namespace CrateSync.Platform.Invoicing.Infrastructure.Persistence;

internal sealed class InvoicingUnitOfWork(InvoicingDbContext dbContext) : IInvoicingUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
