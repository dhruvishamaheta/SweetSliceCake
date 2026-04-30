using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;
using SweetSliceCake.Models;
using SweetSliceCake.ViewModels;

namespace SweetSliceCake.Controllers.Api;

[ApiController]
[Route("api/profile")]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public ProfileController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet("me")]
    public async Task<IActionResult> GetProfile()
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { message = "User not found." });
        }

        var savedAddresses = DeserializeSavedAddresses(user.SavedAddressesJson);
        return Ok(new
        {
            user.Id,
            user.FullName,
            user.Email,
            user.PhoneNumber,
            user.Address,
            user.DateOfBirth,
            user.ProfileImageUrl,
            user.NotificationPreferences,
            SavedAddresses = savedAddresses
        });
    }

    [HttpPut("me")]
    public async Task<IActionResult> UpdateProfile([FromBody] ProfileUpdateRequest request)
    {
        var user = await GetCurrentUserAsync();
        if (user is null)
        {
            return Unauthorized(new { message = "User not found." });
        }

        user.FullName = request.FullName.Trim();
        user.PhoneNumber = request.PhoneNumber.Trim();
        user.Address = request.Address.Trim();
        user.DateOfBirth = request.DateOfBirth;
        user.NotificationPreferences = string.IsNullOrWhiteSpace(request.NotificationPreferences)
            ? "All"
            : request.NotificationPreferences.Trim();
        user.ProfileImageUrl = string.IsNullOrWhiteSpace(request.ProfileImageUrl)
            ? user.ProfileImageUrl
            : request.ProfileImageUrl.Trim();
        user.SavedAddressesJson = JsonSerializer.Serialize(request.SavedAddresses.Where(address => !string.IsNullOrWhiteSpace(address)).Select(address => address.Trim()).ToList());

        await _db.SaveChangesAsync();
        return Ok(new { message = "Profile updated successfully." });
    }

    [HttpGet("reviews")]
    public async Task<IActionResult> GetReviewableOrders()
    {
        var userId = GetUserId();
        var reviewable = await _db.OrderItems
            .AsNoTracking()
            .Include(item => item.Order)
            .Where(item => item.Order != null && item.Order.UserId == userId && item.Order.Status == "Delivered")
            .Select(item => new
            {
                item.OrderId,
                item.CakeId,
                item.CakeName,
                item.Quantity,
                item.UnitPrice,
                item.Order!.OrderNumber
            })
            .ToListAsync();

        return Ok(reviewable);
    }

    private async Task<ApplicationUser?> GetCurrentUserAsync()
    {
        var userId = GetUserId();
        if (string.IsNullOrWhiteSpace(userId))
        {
            return null;
        }

        return await _db.Users.FirstOrDefaultAsync(user => user.Id == userId);
    }

    private string GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    }

    private static List<string> DeserializeSavedAddresses(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }
}
