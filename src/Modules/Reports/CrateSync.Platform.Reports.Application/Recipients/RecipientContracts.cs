namespace CrateSync.Platform.Reports.Application.Recipients;

public sealed record ReportRecipient(
    Guid Id, string Name, string Email, string? Department,
    bool IsActive, bool AllowsFinancialReports, DateTimeOffset UpdatedAtUtc);

public sealed record SaveReportRecipient(
    string Name, string Email, string? Department,
    bool IsActive, bool AllowsFinancialReports);

public interface IReportRecipientStore
{
    Task<IReadOnlyList<ReportRecipient>> ListAsync(Guid tenantId, CancellationToken cancellationToken);
    Task<ReportRecipient?> SaveAsync(Guid tenantId, Guid? id, SaveReportRecipient request,
        CancellationToken cancellationToken);
}

public sealed class DuplicateRecipientException : Exception
{
    public DuplicateRecipientException() : base("This email address already exists in the recipient list.") { }
}
