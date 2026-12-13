namespace CrateSync.Platform.Reports.Application.Delivery;

public sealed record ReportEmail(
    string RecipientName, string RecipientEmail, string Subject,
    string PlainText, string Html, string? AttachmentName = null, byte[]? Attachment = null);

public interface IReportEmailSender
{
    bool IsEnabled { get; }
    Task SendAsync(ReportEmail email, CancellationToken cancellationToken);
}
