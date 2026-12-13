namespace CrateSync.Platform.BuildingBlocks.Application.Events;

public interface IOutboxRetention
{
    Task<int> DeleteProcessedBatchAsync(
        DateTimeOffset cutoffUtc,
        int batchSize,
        CancellationToken cancellationToken = default);
}
