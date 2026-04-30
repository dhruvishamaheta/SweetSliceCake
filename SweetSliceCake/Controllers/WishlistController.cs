using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;
using SweetSliceCake.Models;

namespace SweetSliceCake.Controllers;

[Authorize]
public class WishlistController : Controller
{
    private readonly ApplicationDbContext _db;

    public WishlistController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var items = await _db.WishlistItems
            .Where(w => w.UserId == userId)
            .Include(w => w.Cake)
            .ThenInclude(c => c!.FlavorCategory)
            .Include(w => w.Cake)
            .ThenInclude(c => c!.TypeCategory)
            .ToListAsync();

        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int cakeId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var exists = await _db.WishlistItems.AnyAsync(w => w.UserId == userId && w.CakeId == cakeId);
        if (!exists)
        {
            _db.WishlistItems.Add(new WishlistItem { UserId = userId, CakeId = cakeId });
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAjax(int cakeId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var existing = await _db.WishlistItems.FirstOrDefaultAsync(w => w.UserId == userId && w.CakeId == cakeId);
        var added = false;

        if (existing is null)
        {
            _db.WishlistItems.Add(new WishlistItem { UserId = userId, CakeId = cakeId });
            added = true;
        }
        else
        {
            _db.WishlistItems.Remove(existing);
        }

        await _db.SaveChangesAsync();

        var wishlistCount = await _db.WishlistItems.CountAsync(w => w.UserId == userId);
        var cartCount = await _db.CartItems.Where(c => c.UserId == userId).SumAsync(c => c.Quantity);
        return Json(new { success = true, added, wishlistCount, cartCount });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var item = await _db.WishlistItems.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId);
        if (item is not null)
        {
            _db.WishlistItems.Remove(item);
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAjax(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var item = await _db.WishlistItems.FirstOrDefaultAsync(w => w.Id == id && w.UserId == userId);
        if (item is not null)
        {
            _db.WishlistItems.Remove(item);
            await _db.SaveChangesAsync();
        }

        var wishlistCount = await _db.WishlistItems.CountAsync(w => w.UserId == userId);
        var cartCount = await _db.CartItems.Where(c => c.UserId == userId).SumAsync(c => c.Quantity);
        return Json(new { success = true, wishlistCount, cartCount });
    }
}
