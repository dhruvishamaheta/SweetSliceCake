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
        await SendRegistrationConfirmationEmailAsync(user);

        TempData["SuccessMessage"] = "Registration successful. Please check your inbox and confirm your email before logging in.";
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
        var emailBody = $@"<p>Hello {HtmlEncoder.Default.Encode(user.FullName)},</p>
<p>Thank you for registering with SweetSlice Cake.</p>
<p>Please confirm your email address by <a href='{HtmlEncoder.Default.Encode(callbackUrl ?? string.Empty)}'>clicking here</a>.</p>
<p>After confirmation you can access the site at <a href='{HtmlEncoder.Default.Encode(siteUrl)}'>{HtmlEncoder.Default.Encode(siteUrl)}</a>.</p>";

        await _emailSender.SendEmailAsync(user.Email!, "Confirm your SweetSlice Cake account", emailBody);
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
