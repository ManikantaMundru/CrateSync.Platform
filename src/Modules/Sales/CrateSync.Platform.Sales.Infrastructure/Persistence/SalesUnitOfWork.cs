using CrateSync.Platform.Sales.Application.Abstractions;
using CrateSync.Platform.Sales.Domain.Orders;
using CrateSync.Platform.Sales.Domain.Orders.Events;
using CrateSync.Platform.Sales.Infrastructure.Outbox;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace CrateSync.Platform.Sales.Infrastructure.Persistence;

internal sealed class SalesUnitOfWork(SalesDbContext dbContext, IPublisher publisher) : ISalesUnitOfWork
{
    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var aggregates = dbContext.ChangeTracker.Entries<SalesOrder>()
            .Select(entry => entry.Entity)
            .Where(order => order.DomainEvents.Count > 0)
            .ToArray();
        var events = aggregates.SelectMany(order => order.DomainEvents).ToArray();

        // The order update and its durable invoice event share the same EF transaction.
        // Other integration workflows retain their existing synchronous behaviour.
        var staged = aggregates.SelectMany(order => order.DomainEvents
            .OfType<SalesOrderFulfilledDomainEvent>()
            .Select(domainEvent => SalesOutboxEvents.Create(order, domainEvent)))
            .ToArray();

        if (staged.Length > 0)
            dbContext.Set<SalesOutboxMessage>().AddRange(staged);

        int count;
        try
        {
            count = await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            foreach (var message in staged)
                dbContext.Entry(message).State = EntityState.Detached;
            throw;
        }

        foreach (var aggregate in aggregates)
            aggregate.ClearDomainEvents();

        foreach (var domainEvent in events.Where(domainEvent => domainEvent is not SalesOrderFulfilledDomainEvent))
            await publisher.Publish((object)domainEvent, cancellationToken);

        return count - staged.Length;
    }
}
