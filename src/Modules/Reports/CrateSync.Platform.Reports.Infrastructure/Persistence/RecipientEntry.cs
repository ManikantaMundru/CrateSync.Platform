namespace CrateSync.Platform.Reports.Infrastructure.Persistence;

public sealed class RecipientEntry
{
    public Guid Id { get; set; }
    public Guid TenantId { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string NormalizedEmail { get; set; } = "";
    public string? Department { get; set; }
    public bool IsActive { get; set; }
    public bool AllowsFinancialReports { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
    public DateTimeOffset UpdatedAtUtc { get; set; }
}
