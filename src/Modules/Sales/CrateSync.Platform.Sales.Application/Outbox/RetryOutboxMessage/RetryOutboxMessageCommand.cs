using CrateSync.Platform.BuildingBlocks.Application.Commands;

namespace CrateSync.Platform.Sales.Application.Outbox.RetryOutboxMessage;

public sealed record RetryOutboxMessageCommand(
    Guid TenantId,
    Guid MessageId,
    int ExpectedAttempts) : ICommand<RetryOutboxMessageResult>;

public enum RetryOutboxMessageResult
{
    Scheduled,
    NotFound,
    NotEligible,
    Busy
}

public interface IOutboxRetryScheduler
{
    Task<RetryOutboxMessageResult> ScheduleAsync(
        RetryOutboxMessageCommand command,
        CancellationToken cancellationToken);
}

internal sealed class RetryOutboxMessageCommandHandler(IOutboxRetryScheduler scheduler)
    : ICommandHandler<RetryOutboxMessageCommand, RetryOutboxMessageResult>
{
    public Task<RetryOutboxMessageResult> Handle(
        RetryOutboxMessageCommand request,
        CancellationToken cancellationToken) =>
        scheduler.ScheduleAsync(request, cancellationToken);
}
