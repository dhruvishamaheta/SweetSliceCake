using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;
using SweetSliceCake.Models;
using SweetSliceCake.ViewModels;

namespace SweetSliceCake.Controllers.Api;

[ApiController]
[Route("api/wishlist")]
[Authorize]
public class WishlistController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public WishlistController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetWishlist()
    {
        var userId = GetUserId();
        var items = await LoadWishlistItemsAsync(userId);
        return Ok(BuildWishlistResponse(items));
    }

    [HttpPost("items")]
    public async Task<IActionResult> AddItem([FromBody] WishlistUpsertRequest request)
    {
        var userId = GetUserId();
        var exists = await _db.WishlistItems.AnyAsync(item => item.UserId == userId && item.CakeId == request.CakeId);
        if (!exists)
        {
            _db.WishlistItems.Add(new WishlistItem
            {
                UserId = userId,
                CakeId = request.CakeId
            });
            await _db.SaveChangesAsync();
        }

        return Ok(BuildWishlistResponse(await LoadWishlistItemsAsync(userId)));
    }

    [HttpDelete("items/{id:int}")]
    public async Task<IActionResult> RemoveItem(int id)
    {
        var userId = GetUserId();
        var item = await _db.WishlistItems.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId);
        if (item is null)
        {
            return NotFound(new { message = "Wishlist item not found." });
        }

        _db.WishlistItems.Remove(item);
        await _db.SaveChangesAsync();
        return Ok(BuildWishlistResponse(await LoadWishlistItemsAsync(userId)));
    }

    private string GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    }

    private async Task<List<WishlistItem>> LoadWishlistItemsAsync(string userId)
    {
        return await _db.WishlistItems
            .Where(item => item.UserId == userId)
            .Include(item => item.Cake)
            .ThenInclude(cake => cake!.FlavorCategory)
            .Include(item => item.Cake)
            .ThenInclude(cake => cake!.TypeCategory)
            .ToListAsync();
    }

    private static object BuildWishlistResponse(List<WishlistItem> items)
    {
        return new
        {
            items = items.Select(item => new
            {
                item.Id,
                item.CakeId,
                item.Cake?.Name,
                item.Cake?.ImageUrl,
                item.Cake?.Price,
                Flavor = item.Cake?.FlavorCategory?.Name ?? string.Empty,
                Type = item.Cake?.TypeCategory?.Name ?? string.Empty,
                item.Cake?.StockQuantity
            })
        };
    }
}
