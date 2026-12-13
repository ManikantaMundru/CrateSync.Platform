namespace CrateSync.Platform.Reports.Infrastructure.Persistence;

public sealed class ReportEmailPreference
{
    public Guid TenantId { get; set; }
    public bool Enabled { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
