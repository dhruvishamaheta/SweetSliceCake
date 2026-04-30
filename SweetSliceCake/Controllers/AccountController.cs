using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using SweetSliceCake.Models;

namespace SweetSliceCake.Controllers;

[AllowAnonymous]
public class AccountController : Controller
{
    private const string FirstLoginClaimType = "FirstLoginNotificationSent";
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly SignInManager<ApplicationUser> _signInManager;
    private readonly IEmailSender _emailSender;
    private readonly ILogger<AccountController> _logger;
    private readonly IConfiguration _configuration;

    public AccountController(
        UserManager<ApplicationUser> userManager,
        SignInManager<ApplicationUser> signInManager,
        IEmailSender emailSender,
        ILogger<AccountController> logger,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _signInManager = signInManager;
        _emailSender = emailSender;
        _logger = logger;
        _configuration = configuration;
    }

    [HttpGet]
    public IActionResult Register(string? returnUrl = null)
    {
        return View(new RegisterViewModel
        {
            ReturnUrl = returnUrl ?? Url.Content("~/")
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Email,
            Email = model.Email,
            FullName = model.FullName
        };

        var result = await _userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }
            return View(model);
        }

        _logger.LogInformation("New user registered: {Email}", model.Email);
        
        try
        {
            await SendRegistrationConfirmationEmailAsync(user);
            TempData["SuccessMessage"] = "Registration successful! Please check your inbox and confirm your email before logging in.";
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to send registration email to {Email}", user.Email);
            TempData["WarningMessage"] = "Registration successful! However, we couldn't send the confirmation email. Please check your email settings or contact support.";
        }
        
        return RedirectToAction(nameof(Login), new { returnUrl = model.ReturnUrl });
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        return View(new LoginViewModel
        {
            ReturnUrl = returnUrl ?? Url.Content("~/")
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _userManager.FindByEmailAsync(model.Email);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Invalid login attempt.");
            return View(model);
        }

        if (_userManager.Options.SignIn.RequireConfirmedAccount && !await _userManager.IsEmailConfirmedAsync(user))
        {
            ModelState.AddModelError(string.Empty, "You must confirm your email before logging in. Check your inbox for the confirmation link.");
            return View(model);
        }

        var result = await _signInManager.PasswordSignInAsync(model.Email, model.Password, model.RememberMe, lockoutOnFailure: false);
        if (result.Succeeded)
        {
            _logger.LogInformation("User logged in: {Email}", model.Email);
            await SendFirstLoginNotificationAsync(user);
            return LocalRedirect(model.ReturnUrl ?? Url.Content("~/"));
        }

        if (result.IsLockedOut)
        {
            _logger.LogWarning("User account locked out: {Email}", model.Email);
            return RedirectToAction("Lockout", "Account");
        }

        ModelState.AddModelError(string.Empty, "Invalid login attempt.");
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> ConfirmEmail(string userId, string code)
    {
        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code))
        {
            return RedirectToAction(nameof(Login));
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return RedirectToAction(nameof(Login));
        }

        var decodedToken = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
        var result = await _userManager.ConfirmEmailAsync(user, decodedToken);
        if (!result.Succeeded)
        {
            TempData["ErrorMessage"] = "Email confirmation failed. Please request a new confirmation email.";
            return RedirectToAction(nameof(Login));
        }

        TempData["SuccessMessage"] = "Your email has been confirmed. You can now log in.";
        return RedirectToAction(nameof(Login));
    }

    private async Task SendRegistrationConfirmationEmailAsync(ApplicationUser user)
    {
        var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
        var encodedCode = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
        var callbackUrl = Url.Action(
            nameof(ConfirmEmail),
            "Account",
            new { userId = user.Id, code = encodedCode },
            Request.Scheme);

        var siteUrl = GetSiteUrl();
        var emailBody = $@"<html>
<head>
    <style>
        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #333; }}
        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
        .header {{ background-color: #d32f2f; color: white; padding: 20px; text-align: center; border-radius: 5px 5px 0 0; }}
        .content {{ background-color: #f9f9f9; padding: 20px; border: 1px solid #ddd; border-radius: 0 0 5px 5px; }}
        .login-info {{ background-color: #fff3cd; padding: 15px; border-left: 4px solid #ffc107; margin: 20px 0; border-radius: 3px; }}
        .login-info strong {{ color: #856404; }}
        .button {{ display: inline-block; padding: 12px 24px; background-color: #d32f2f; color: white; text-decoration: none; border-radius: 5px; margin: 20px 0; }}
        .footer {{ text-align: center; margin-top: 20px; font-size: 12px; color: #999; }}
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>Welcome to SweetSlice Cake! 🎂</h1>
        </div>
        <div class='content'>
            <p>Hello <strong>{HtmlEncoder.Default.Encode(user.FullName)}</strong>,</p>
            
            <p>Thank you for registering with <strong>SweetSlice Cake</strong>! We're excited to have you on board.</p>
            
            <div class='login-info'>
                <h3>Your Login Credentials:</h3>
                <p><strong>Email:</strong> {HtmlEncoder.Default.Encode(user.Email)}</p>
                <p><strong>Password:</strong> The password you created during registration</p>
                <p><em>Please keep your login credentials secure and do not share them with anyone.</em></p>
            </div>
            
            <p>To complete your registration, please confirm your email address by clicking the button below:</p>
            
            <div style='text-align: center;'>
                <a href='{HtmlEncoder.Default.Encode(callbackUrl ?? string.Empty)}' class='button'>Confirm Email Address</a>
            </div>
            
            <p>Or copy and paste this link in your browser:<br/>
            <small>{HtmlEncoder.Default.Encode(callbackUrl ?? string.Empty)}</small></p>
            
            <p>After confirmation, you can access the SweetSlice Cake website at:<br/>
            <a href='{HtmlEncoder.Default.Encode(siteUrl)}'>{HtmlEncoder.Default.Encode(siteUrl)}</a></p>
            
            <p>If you did not create this account, please ignore this email.</p>
            
            <div class='footer'>
                <p>© 2026 SweetSlice Cake. All rights reserved.</p>
            </div>
        </div>
    </div>
</body>
</html>";

        await _emailSender.SendEmailAsync(user.Email!, "Welcome to SweetSlice Cake - Confirm Your Account", emailBody);
    }

    private async Task SendFirstLoginNotificationAsync(ApplicationUser user)
    {
        var claims = await _userManager.GetClaimsAsync(user);
        if (claims.Any(c => c.Type == FirstLoginClaimType && c.Value == "true"))
        {
            return;
        }

        var siteUrl = GetSiteUrl();
        var emailBody = $@"<p>Hello {HtmlEncoder.Default.Encode(user.FullName)},</p>
<p>You have successfully signed in for the first time.</p>
<p>Click here to access the site: <a href='{HtmlEncoder.Default.Encode(siteUrl)}'>{HtmlEncoder.Default.Encode(siteUrl)}</a></p>";

        await _emailSender.SendEmailAsync(user.Email!, "Welcome to SweetSlice - New Sign-In Alert", emailBody);
        await _userManager.AddClaimAsync(user, new Claim(FirstLoginClaimType, "true"));
    }

    private string GetSiteUrl()
    {
        var configuredSiteUrl = _configuration["AppSettings:SiteUrl"];
        if (!string.IsNullOrWhiteSpace(configuredSiteUrl))
        {
            return configuredSiteUrl.TrimEnd('/');
        }

        return Request == null ? string.Empty : $"{Request.Scheme}://{Request.Host}";
    }
}
