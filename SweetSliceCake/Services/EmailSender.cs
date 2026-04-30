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
    private readonly ILogger<EmailSender> _logger;

    public EmailSender(IOptions<EmailSettings> settings, ILogger<EmailSender> logger)
    {
        _settings = settings.Value;
        _logger = logger;
    }

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        try
        {
            var mailServer = _settings.MailServer?.Trim();
            if (string.IsNullOrWhiteSpace(mailServer))
            {
                _logger.LogError("SMTP settings are not configured. Check EmailSettings in appsettings.json.");
                throw new InvalidOperationException("SMTP settings are not configured. Check EmailSettings in appsettings.json.");
            }

            var senderEmail = _settings.SenderEmail?.Trim();
            var senderName = _settings.SenderName?.Trim() ?? string.Empty;
            var mailUsername = _settings.MailUsername?.Trim() ?? string.Empty;
            var mailPassword = _settings.MailPassword?.Trim() ?? string.Empty;
            mailPassword = new string(mailPassword.Where(character => !char.IsWhiteSpace(character)).ToArray());

            if (string.IsNullOrWhiteSpace(senderEmail))
            {
                _logger.LogError("SenderEmail is not configured in EmailSettings.");
                throw new InvalidOperationException("SenderEmail is not configured.");
            }

            if (string.IsNullOrWhiteSpace(mailUsername) || string.IsNullOrWhiteSpace(mailPassword))
            {
                _logger.LogError("MailUsername or MailPassword is not configured in EmailSettings.");
                throw new InvalidOperationException("MailUsername or MailPassword is not configured.");
            }

            _logger.LogInformation("Preparing to send email to {Email} with subject '{Subject}'", email, subject);

            using var mailMessage = new MailMessage
            {
                From = new MailAddress(senderEmail, senderName),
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

            _logger.LogInformation("Connecting to SMTP server {Server}:{Port} with SSL={UseSsl}", mailServer, _settings.MailPort, _settings.UseSsl);
            await smtpClient.SendMailAsync(mailMessage);
            _logger.LogInformation("Email successfully sent to {Email}", email);
        }
        catch (SmtpException ex)
        {
            _logger.LogError(ex, "SMTP error occurred while sending email to {Email}. Status Code: {StatusCode}", email, ex.StatusCode);
            throw new InvalidOperationException($"Failed sending email to '{email}'. SMTP Error: {ex.Message}", ex);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Unexpected error occurred while sending email to {Email}", email);
            throw;
        }
    }
}
    
