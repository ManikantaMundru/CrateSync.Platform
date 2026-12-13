namespace CrateSync.Platform.Tenancy.Infrastructure.Persistence.Activity;

public sealed class ActivityEntry
{
    public Guid Id { get; init; }
    public Guid TenantId { get; init; }
    public Guid ActorId { get; init; }
    public DateTimeOffset OccurredAtUtc { get; init; }
    public string Operation { get; init; } = string.Empty;
    public string Method { get; init; } = string.Empty;
    public int StatusCode { get; init; }
    public string CorrelationId { get; init; } = string.Empty;
}
