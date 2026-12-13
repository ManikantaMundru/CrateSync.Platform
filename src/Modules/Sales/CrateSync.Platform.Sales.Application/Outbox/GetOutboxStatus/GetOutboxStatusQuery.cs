using CrateSync.Platform.BuildingBlocks.Application.Queries;

namespace CrateSync.Platform.Sales.Application.Outbox.GetOutboxStatus;

public sealed record GetOutboxStatusQuery(Guid? TenantId, int Page, int PageSize)
    : IQuery<OutboxStatusResponse>;

public sealed record OutboxSummary(
    long Pending,
    long Ready,
    long Retrying,
    long Processed,
    DateTimeOffset? OldestPendingAtUtc);

public sealed record OutboxPendingEntry(
    Guid Id,
    Guid TenantId,
    string EventType,
    DateTimeOffset OccurredAtUtc,
    DateTimeOffset NextAttemptAtUtc,
    int Attempts,
    string? LastError);

public sealed record OutboxStatusResponse(
    DateTimeOffset AsOfUtc,
    OutboxSummary Summary,
    IReadOnlyList<OutboxPendingEntry> Items,
    int Page,
    int PageSize,
    bool HasMore);

public interface IOutboxStatusReader
{
    Task<OutboxStatusResponse> GetAsync(
        GetOutboxStatusQuery query,
        CancellationToken cancellationToken);
}

internal sealed class GetOutboxStatusQueryHandler(IOutboxStatusReader reader)
    : IQueryHandler<GetOutboxStatusQuery, OutboxStatusResponse>
{
    public Task<OutboxStatusResponse> Handle(
        GetOutboxStatusQuery request,
        CancellationToken cancellationToken) =>
        reader.GetAsync(request, cancellationToken);
}
