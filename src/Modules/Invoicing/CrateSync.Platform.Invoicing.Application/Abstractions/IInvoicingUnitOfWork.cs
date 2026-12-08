namespace CrateSync.Platform.Invoicing.Application.Abstractions;

public interface IInvoicingUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
