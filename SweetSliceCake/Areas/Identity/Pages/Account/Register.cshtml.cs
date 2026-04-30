using System.ComponentModel.DataAnnotations;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using SweetSliceCake.Models;
using Microsoft.Extensions.Configuration;

namespace SweetSliceCake.Areas.Identity.Pages.Account;

[AllowAnonymous]
public class RegisterModel : PageModel
{
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILogger<RegisterModel> _logger;
    private readonly IEmailSender _emailSender;
    private readonly IConfiguration _configuration;

    public RegisterModel(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailSender emailSender,
        ILogger<RegisterModel> logger,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailSender = emailSender;
        _logger = logger;
        _configuration = configuration;
    }

    [BindProperty]
    public InputModel Input { get; set; } = new();

    public string ReturnUrl { get; set; } = string.Empty;

    public IList<AuthenticationScheme>? ExternalLogins { get; set; }

    public class InputModel
    {
        [Required]
        [Display(Name = "Full Name")]
        [StringLength(100, MinimumLength = 2)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Required]
        [StringLength(100, ErrorMessage = "The {0} must be at least {2} and at max {1} characters long.", MinimumLength = 6)]
        [DataType(DataType.Password)]
        [Display(Name = "Password")]
        public string Password { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Display(Name = "Confirm password")]
        [Compare("Password", ErrorMessage = "The password and confirmation password do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public async Task OnGetAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl ?? Url.Content("~/");
        ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        returnUrl ??= Url.Content("~/");
        ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

        if (!ModelState.IsValid)
        {
            ReturnUrl = returnUrl;
            return Page();
        }

        var user = new ApplicationUser
        {
            UserName = Input.Email,
            Email = Input.Email,
            FullName = Input.FullName
        };

        var result = await _userManager.CreateAsync(user, Input.Password);

        if (result.Succeeded)
        {
            _logger.LogInformation("User created a new account with password.");

            try
            {
                await SendWelcomeEmailAsync(user);

                if (_userManager.Options.SignIn.RequireConfirmedAccount)
                {
                    await SendConfirmationEmailAsync(user, returnUrl);
                    await SendAdminNotificationAsync(user);
                    return RedirectToPage("RegisterConfirmation", new { email = Input.Email, returnUrl });
                }

                await SendAdminNotificationAsync(user);
                TempData["SuccessMessage"] = "Registration successful. A welcome email has been sent to your inbox.";
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send registration email to {Email}", user.Email);
                TempData["WarningMessage"] = "Registration successful, but the email could not be sent. Please check SMTP settings.";
            }

            await _signInManager.SignInAsync(user, isPersistent: false);
            return LocalRedirect(returnUrl);
        }

        foreach (var error in result.Errors)
        {
            ModelState.AddModelError(string.Empty, error.Description);
        }

        ReturnUrl = returnUrl;
        return Page();
    }

    private async Task SendConfirmationEmailAsync(ApplicationUser user, string returnUrl)
    {
        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
        var callbackUrl = Url.Page(
            "/Account/ConfirmEmail",
            pageHandler: null,
            values: new { area = "Identity", userId = user.Id, code, returnUrl },
            protocol: Request.Scheme);

        var emailBody = $@"<p>Hello {HtmlEncoder.Default.Encode(user.FullName!)},</p>
<p>Please confirm your account by <a href='{HtmlEncoder.Default.Encode(callbackUrl!)}'>clicking here</a>.</p>
<p>After confirmation, return to the site: <a href='{HtmlEncoder.Default.Encode(GetSiteUrl())}'>{HtmlEncoder.Default.Encode(GetSiteUrl())}</a></p>";

        await _emailSender.SendEmailAsync(user.Email!, "Confirm your SweetSlice Cake account", emailBody);
    }

    private async Task SendWelcomeEmailAsync(ApplicationUser user)
    {
        var siteUrl = GetSiteUrl();
        var loginUrl = Url.Page(
            "/Account/Login",
            pageHandler: null,
            values: new { area = "Identity", returnUrl = Url.Content("~/") },
            protocol: Request.Scheme) ?? siteUrl;

        var emailBody = $@"<html>
<head>
    <style>
        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #333; }}
        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
        .header {{ background-color: #d32f2f; color: white; padding: 20px; text-align: center; border-radius: 6px 6px 0 0; }}
        .content {{ background-color: #fff; padding: 24px; border: 1px solid #ddd; border-top: 0; border-radius: 0 0 6px 6px; }}
        .box {{ background: #fff7e6; border-left: 4px solid #ffb300; padding: 14px 16px; margin: 18px 0; }}
        .button {{ display: inline-block; padding: 12px 22px; background-color: #d32f2f; color: #fff !important; text-decoration: none; border-radius: 5px; }}
        .small {{ color: #666; font-size: 12px; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>Welcome to SweetSlice Cake</h1>
        </div>
        <div class='content'>
            <p>Hello <strong>{HtmlEncoder.Default.Encode(user.FullName ?? string.Empty)}</strong>,</p>
            <p>Your account has been created successfully.</p>
            <div class='box'>
                <p><strong>Login Email:</strong> {HtmlEncoder.Default.Encode(user.Email ?? string.Empty)}</p>
                <p><strong>Password:</strong> Use the password you created during registration</p>
            </div>
            <p>You can log in using the button below:</p>
            <p><a class='button' href='{HtmlEncoder.Default.Encode(loginUrl)}'>Go to Login</a></p>
            <p class='small'>If you did not create this account, you can ignore this email.</p>
            <p class='small'>Website: <a href='{HtmlEncoder.Default.Encode(siteUrl)}'>{HtmlEncoder.Default.Encode(siteUrl)}</a></p>
        </div>
    </div>
</body>
</html>";

        await _emailSender.SendEmailAsync(user.Email!, "Welcome to SweetSlice Cake", emailBody);
    }

    private async Task SendAdminNotificationAsync(ApplicationUser user)
    {
        var adminEmail = _configuration["AppSettings:AdminNotificationEmail"];
        if (string.IsNullOrWhiteSpace(adminEmail))
        {
            return;
        }

        var emailBody = $@"<p>A new user account was created:</p>
<ul>
    <li><strong>Name:</strong> {HtmlEncoder.Default.Encode(user.FullName)}</li>
    <li><strong>Email:</strong> {HtmlEncoder.Default.Encode(user.Email!)}</li>
</ul>
<p>Visit the site: <a href='{HtmlEncoder.Default.Encode(GetSiteUrl())}'>{HtmlEncoder.Default.Encode(GetSiteUrl())}</a></p>";

        await _emailSender.SendEmailAsync(adminEmail, "New user registration notification", emailBody);
    }

    private string GetSiteUrl()
    {
        var siteUrl = _configuration["AppSettings:SiteUrl"];
        if (!string.IsNullOrWhiteSpace(siteUrl))
        {
            return siteUrl.TrimEnd('/');
        }

        return $"{Request.Scheme}://{Request.Host}";
    }
}
