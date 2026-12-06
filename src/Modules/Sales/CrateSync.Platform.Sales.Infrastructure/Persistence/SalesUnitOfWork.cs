using CrateSync.Platform.Sales.Application.Abstractions;
using CrateSync.Platform.Sales.Domain.Orders;
using MediatR;

namespace CrateSync.Platform.Sales.Infrastructure.Persistence;

internal sealed class SalesUnitOfWork(SalesDbContext dbContext, IPublisher publisher) : ISalesUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var aggregates = dbContext.ChangeTracker.Entries<SalesOrder>()
            .Select(x => x.Entity).Where(x => x.DomainEvents.Count > 0).ToArray();
        var events = aggregates.SelectMany(x => x.DomainEvents).ToArray();
        var count = await dbContext.SaveChangesAsync(cancellationToken);
        // Clear before publishing: handlers may save this same scoped context.
        foreach (var aggregate in aggregates) aggregate.ClearDomainEvents();
        foreach (var domainEvent in events)
            await publisher.Publish((object)domainEvent, cancellationToken);
        return count;
    }
}
