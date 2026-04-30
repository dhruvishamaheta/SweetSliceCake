using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using SweetSliceCake.Services;

namespace SweetSliceCake.Controllers.Api;

/// <summary>
/// Email testing controller for diagnosing email configuration issues
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class EmailTestController : ControllerBase
{
    private readonly IEmailSender _emailSender;
    private readonly ILogger<EmailTestController> _logger;
    private readonly IConfiguration _configuration;

    public EmailTestController(
        IEmailSender emailSender,
        ILogger<EmailTestController> logger,
        IConfiguration configuration)
    {
        _emailSender = emailSender;
        _logger = logger;
        _configuration = configuration;
    }

    /// <summary>
    /// GET /api/emailtest/config - Check email configuration
    /// </summary>
    [HttpGet("config")]
    public IActionResult CheckConfiguration()
    {
        try
        {
            var emailSettings = _configuration.GetSection("EmailSettings");
            var config = new
            {
                MailServer = emailSettings["MailServer"],
                MailPort = emailSettings["MailPort"],
                UseSsl = emailSettings["UseSsl"],
                SenderName = emailSettings["SenderName"],
                SenderEmail = emailSettings["SenderEmail"],
                MailUsername = emailSettings["MailUsername"],
                MailPassword = string.IsNullOrEmpty(emailSettings["MailPassword"]) ? "NOT SET" : "SET (hidden)",
                Status = "Configuration loaded successfully"
            };

            _logger.LogInformation("Email config check: {@Config}", config);
            return Ok(config);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking email configuration");
            return BadRequest(new { error = ex.Message });
        }
    }

    /// <summary>
    /// POST /api/emailtest/send - Send test email
    /// Body: { "toEmail": "test@example.com", "subject": "Test Email", "message": "This is a test" }
    /// </summary>
    [HttpPost("send")]
    public async Task<IActionResult> SendTestEmail([FromBody] SendEmailRequest request)
    {
        if (string.IsNullOrWhiteSpace(request?.ToEmail))
        {
            return BadRequest(new { error = "Email address is required" });
        }

        try
        {
            _logger.LogInformation("Attempting to send test email to {Email}", request.ToEmail);

            var emailBody = $@"<html>
<head>
    <style>
        body {{ font-family: Arial, sans-serif; }}
        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; background-color: #f5f5f5; }}
        .header {{ background-color: #d32f2f; color: white; padding: 20px; text-align: center; border-radius: 5px; }}
        .content {{ background-color: white; padding: 20px; border: 1px solid #ddd; margin-top: 10px; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>🎉 Email Configuration Test - SUCCESS!</h1>
        </div>
        <div class='content'>
            <p>Dear User,</p>
            <p>This is a test email from your SweetSlice Cake application.</p>
            <p><strong>Subject:</strong> {request.Subject ?? "Test Email"}</p>
            <p><strong>Message:</strong> {request.Message ?? "This is a test email to verify your email configuration is working correctly."}</p>
            <p><strong>Sent at:</strong> {DateTime.Now:yyyy-MM-dd HH:mm:ss}</p>
            <p>If you received this email, your SMTP configuration is working properly!</p>
            <hr />
            <p><em>This is an automated test email. You can safely delete this message.</em></p>
        </div>
    </div>
</body>
</html>";

            await _emailSender.SendEmailAsync(
                request.ToEmail,
                request.Subject ?? "🎂 SweetSlice Cake - Email Test",
                emailBody);

            _logger.LogInformation("Test email sent successfully to {Email}", request.ToEmail);
            return Ok(new { message = "Email sent successfully!", recipientEmail = request.ToEmail });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send test email to {Email}", request.ToEmail);
            return StatusCode(500, new
            {
                error = "Failed to send email",
                details = ex.Message,
                innerException = ex.InnerException?.Message
            });
        }
    }
}

public class SendEmailRequest
{
    public string ToEmail { get; set; }
    public string Subject { get; set; }
    public string Message { get; set; }
}
