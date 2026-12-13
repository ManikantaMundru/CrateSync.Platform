namespace CrateSync.Platform.Reports.Infrastructure.Persistence;

public sealed class ReportSchedule
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public Guid RecipientId { get; set; }
    public string ReportId { get; set; } = "";
    public int LocalMinute { get; set; }
    public bool Enabled { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class ReportDelivery
{
    public Guid ScheduleId { get; set; }
    public DateOnly LocalDate { get; set; }
    public Guid TenantId { get; set; }
    public string Status { get; set; } = "";
    public DateTimeOffset StartedAtUtc { get; set; }
    public DateTimeOffset? CompletedAtUtc { get; set; }
}
