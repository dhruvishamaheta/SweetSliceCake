using System.Net;
using System.Net.Mail;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Options;

namespace SweetSliceCake.Services;

public sealed class EmailSettings
{
    public string MailServer { get; set; } = string.Empty;
    public int MailPort { get; set; } = 587;
    public bool UseSsl { get; set; } = true;
    public string SenderName { get; set; } = string.Empty;
    public string SenderEmail { get; set; } = string.Empty;
    public string MailUsername { get; set; } = string.Empty;
    public string MailPassword { get; set; } = string.Empty;
}

public class EmailSender : IEmailSender
{
    private readonly EmailSettings _settings;

    public EmailSender(IOptions<EmailSettings> settings)
    {
        _settings = settings.Value;
    }

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        var mailServer = _settings.MailServer?.Trim();
        if (string.IsNullOrWhiteSpace(mailServer))
        {
            throw new InvalidOperationException("SMTP settings are not configured. Check EmailSettings in appsettings.json.");
        }

        var senderEmail = _settings.SenderEmail?.Trim();
        var senderName = _settings.SenderName?.Trim() ?? string.Empty;
        var mailUsername = _settings.MailUsername?.Trim() ?? string.Empty;
        var mailPassword = _settings.MailPassword?.Trim() ?? string.Empty;

        using var mailMessage = new MailMessage
        {
            From = new MailAddress(senderEmail ?? throw new InvalidOperationException("SenderEmail is not configured."), senderName),
            Subject = subject,
            Body = htmlMessage,
            IsBodyHtml = true
        };

        mailMessage.To.Add(email);

        using var smtpClient = new SmtpClient
        {
            Host = mailServer,
            Port = _settings.MailPort,
            EnableSsl = _settings.UseSsl,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(mailUsername, mailPassword),
            Timeout = 20000
        };

        try
        {
            await smtpClient.SendMailAsync(mailMessage);
        }
        catch (SmtpException ex)
        {
            throw new InvalidOperationException($"Failed sending email via SMTP host '{mailServer}'. {ex.Message}", ex);
        }
    }
}
    
