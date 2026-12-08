namespace CrateSync.Platform.BuildingBlocks.Application.Events;

/// <summary>
/// Dispatches one eligible durable message. Implementations own their module's
/// persistence, concurrency control and retry policy.
/// </summary>
public interface IOutboxDispatcher
{
    Task<bool> DispatchNextAsync(CancellationToken cancellationToken = default);
}
