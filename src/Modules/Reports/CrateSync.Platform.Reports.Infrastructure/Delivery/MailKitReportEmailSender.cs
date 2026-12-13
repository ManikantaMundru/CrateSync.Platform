using CrateSync.Platform.Reports.Application.Delivery;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using MimeKit;

namespace CrateSync.Platform.Reports.Infrastructure.Delivery;

public sealed class MailKitReportEmailSender(IConfiguration configuration) : IReportEmailSender
{
    public bool IsEnabled => bool.TryParse(configuration["Reports:Email:Enabled"], out var enabled) && enabled;

    public async Task SendAsync(ReportEmail email, CancellationToken cancellationToken)
    {
        if (!IsEnabled)
            throw new InvalidOperationException("Report email delivery is disabled.");

        var settings = configuration.GetSection("Reports:Email");
        var host = settings["Host"];
        var username = settings["Username"];
        var password = settings["Password"];
        var from = settings["FromAddress"];
        var security = settings["Security"] ?? "StartTls";
        if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(from) ||
            string.IsNullOrWhiteSpace(username) != string.IsNullOrWhiteSpace(password) ||
            !int.TryParse(settings["Port"] ?? "587", out var port) || port is < 1 or > 65535)
            throw new InvalidOperationException("Report email configuration is incomplete.");

        var socketOptions = security switch
        {
            "StartTls" => SecureSocketOptions.StartTls,
            "SslOnConnect" => SecureSocketOptions.SslOnConnect,
            _ => throw new InvalidOperationException("SMTP must use mandatory TLS.")
        };

        if (email.Attachment is { Length: > 10485760 })
            throw new InvalidOperationException("Report attachment exceeds 10 MiB.");

        using var message = new MimeMessage();
        message.From.Add(new MailboxAddress(settings["FromName"] ?? "CrateSync Reports", from));
        message.To.Add(new MailboxAddress(email.RecipientName, email.RecipientEmail));
        message.Subject = email.Subject;
        var body = new BodyBuilder { TextBody = email.PlainText, HtmlBody = email.Html };
        if (email.Attachment is not null)
            body.Attachments.Add(email.AttachmentName ?? "report.xlsx", email.Attachment,
                ContentType.Parse("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"));
        message.Body = body.ToMessageBody();

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(30));
        using var client = new SmtpClient();
        await client.ConnectAsync(host, port, socketOptions, timeout.Token);
        if (!string.IsNullOrWhiteSpace(username))
            await client.AuthenticateAsync(username, password!, timeout.Token);

        var request = new SmtpSendRequest(message);
        await client.SendAsync(request, timeout.Token);
        // Once SMTP accepts the message, a failed QUIT must not signal a failed send.
        try { await client.DisconnectAsync(true, timeout.Token); }
        catch (Exception) { /* SMTP acceptance already completed. */ }
    }
}
