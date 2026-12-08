using CrateSync.Platform.BuildingBlocks.Application.Events;

namespace CrateSync.Platform.Api.Background;

internal sealed class OutboxWorker(
    IServiceScopeFactory scopeFactory,
    ILogger<OutboxWorker> logger,
    IConfiguration configuration) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Outbox:Enabled", true))
            return;

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));

        do
        {
            try
            {
                // Discover module dispatchers without introducing host dependencies into modules.
                // Create a fresh scope for every message so EF tracking cannot leak across retries.
                for (var index = 0; index < 20; index++)
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var dispatchers = scope.ServiceProvider.GetServices<IOutboxDispatcher>();
                    var handled = false;
                    foreach (var dispatcher in dispatchers)
                        handled |= await dispatcher.DispatchNextAsync(stoppingToken);

                    if (!handled)
                        break;
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogWarning("Outbox polling failed ({ExceptionType}); polling will retry.",
                    exception.GetType().Name);
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
