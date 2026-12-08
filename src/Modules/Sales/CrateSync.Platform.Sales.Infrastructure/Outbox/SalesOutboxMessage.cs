namespace CrateSync.Platform.Sales.Infrastructure.Outbox;

internal sealed class SalesOutboxMessage
{
    private SalesOutboxMessage()
    {
    }

    public SalesOutboxMessage(Guid id, Guid tenantId, string eventType, string payload, DateTimeOffset occurredAtUtc)
    {
        Id = id;
        TenantId = tenantId;
        EventType = eventType;
        Payload = payload;
        OccurredAtUtc = occurredAtUtc;
        NextAttemptAtUtc = occurredAtUtc;
    }

    public Guid Id { get; private set; }
    public Guid TenantId { get; private set; }
    public string EventType { get; private set; } = null!;
    public string Payload { get; private set; } = null!;
    public DateTimeOffset OccurredAtUtc { get; private set; }
    public DateTimeOffset NextAttemptAtUtc { get; private set; }
    public DateTimeOffset? ProcessedAtUtc { get; private set; }
    public int Attempts { get; private set; }
    public string? LastError { get; private set; }
}
