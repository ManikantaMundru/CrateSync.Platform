using CrateSync.Platform.BuildingBlocks.Application.Events;

namespace CrateSync.Platform.Api.Background;

internal sealed class OutboxRetentionWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxRetentionWorker> logger,
    IConfiguration configuration,
    TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Outbox:Enabled", true) ||
            !configuration.GetValue("Outbox:Retention:Enabled", false))
            return;

        var retentionDays = configuration.GetValue("Outbox:Retention:Days", 90);
        var batchSize = configuration.GetValue("Outbox:Retention:BatchSize", 250);
        var intervalMinutes = configuration.GetValue("Outbox:Retention:IntervalMinutes", 60);

        if (retentionDays is < 7 or > 3650 ||
            batchSize is < 1 or > 1000 ||
            intervalMinutes is < 5 or > 1440)
        {
            logger.LogError("Outbox retention configuration is invalid. Cleanup is disabled.");
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(intervalMinutes));

        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var cutoff = clock.GetUtcNow().AddDays(-retentionDays);

                    foreach (var retention in scope.ServiceProvider.GetServices<IOutboxRetention>())
                    {
                        var deleted = await retention.DeleteProcessedBatchAsync(
                            cutoff, batchSize, stoppingToken);

                        if (deleted > 0)
                        {
                            logger.LogInformation(
                                "Outbox retention removed {Count} processed events older than {CutoffUtc}.",
                                deleted, cutoff);
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    return;
                }
                catch (Exception exception)
                {
                    logger.LogWarning(
                        "Outbox retention failed ({ExceptionType}); cleanup will retry at the next interval.",
                        exception.GetType().Name);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal host shutdown.
        }
    }
}
