using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;
using SweetSliceCake.Models;
using SweetSliceCake.ViewModels;

namespace SweetSliceCake.Controllers;

[Authorize]
public class CartController : Controller
{
    private readonly ApplicationDbContext _db;

    public CartController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var items = await _db.CartItems
            .Where(c => c.UserId == userId)
            .Include(c => c.Cake)
            .ToListAsync();

        var subtotal = items.Sum(i => (i.Cake?.Price ?? 0) * i.Quantity);
        var tax = Math.Round(subtotal * 0.05m, 2);
        var discount = 0m;

        return View(new CartViewModel
        {
            Items = items,
            Subtotal = subtotal,
            Discount = discount,
            Tax = tax,
            Total = subtotal + tax - discount
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(int cakeId, int quantity = 1, string? customMessage = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var cake = await _db.Cakes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cakeId);
        if (cake is null || !cake.IsInStock)
        {
            TempData["CartMessage"] = "This cake is currently out of stock.";
            return RedirectToAction(nameof(Index));
        }

        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.CakeId == cakeId);
        var requestedQuantity = Math.Max(1, quantity);

        if (item is null)
        {
            if (requestedQuantity > cake.StockQuantity)
            {
                TempData["CartMessage"] = $"Only {cake.StockQuantity} item(s) available right now.";
                return RedirectToAction(nameof(Index));
            }

            _db.CartItems.Add(new CartItem
            {
                UserId = userId,
                CakeId = cakeId,
                Quantity = requestedQuantity,
                CustomMessage = (customMessage ?? string.Empty).Trim()
            });
        }
        else
        {
            var updatedQuantity = item.Quantity + requestedQuantity;
            if (updatedQuantity > cake.StockQuantity)
            {
                TempData["CartMessage"] = $"Only {cake.StockQuantity} item(s) available right now.";
                return RedirectToAction(nameof(Index));
            }

            item.Quantity = updatedQuantity;
            if (!string.IsNullOrWhiteSpace(customMessage))
            {
                item.CustomMessage = customMessage.Trim();
            }
        }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BuyNow(int cakeId, int quantity = 1, string? customMessage = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var cake = await _db.Cakes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cakeId);
        if (cake is null || !cake.IsInStock)
        {
            TempData["CartMessage"] = "This cake is currently out of stock.";
            return RedirectToAction(nameof(Index));
        }

        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.CakeId == cakeId);
        var requestedQuantity = Math.Max(1, quantity);

        if (item is null)
        {
            if (requestedQuantity > cake.StockQuantity)
            {
                TempData["CartMessage"] = $"Only {cake.StockQuantity} item(s) available right now.";
                return RedirectToAction(nameof(Index));
            }

            _db.CartItems.Add(new CartItem
            {
                UserId = userId,
                CakeId = cakeId,
                Quantity = requestedQuantity,
                CustomMessage = (customMessage ?? string.Empty).Trim()
            });
        }
        else
        {
            var updatedQuantity = item.Quantity + requestedQuantity;
            if (updatedQuantity > cake.StockQuantity)
            {
                TempData["CartMessage"] = $"Only {cake.StockQuantity} item(s) available right now.";
                return RedirectToAction(nameof(Index));
            }

            item.Quantity = updatedQuantity;
            if (!string.IsNullOrWhiteSpace(customMessage))
            {
                item.CustomMessage = customMessage.Trim();
            }
        }

        await _db.SaveChangesAsync();
        return RedirectToAction("Address", "Checkout");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddAjax(int cakeId, int quantity = 1, string? customMessage = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var cake = await _db.Cakes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == cakeId);
        if (cake is null || !cake.IsInStock)
        {
            return Json(new { success = false, message = "This cake is currently out of stock." });
        }

        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.CakeId == cakeId);
        var requestedQuantity = Math.Max(1, quantity);

        if (item is null)
        {
            if (requestedQuantity > cake.StockQuantity)
            {
                return Json(new { success = false, message = $"Only {cake.StockQuantity} item(s) available right now." });
            }

            _db.CartItems.Add(new CartItem
            {
                UserId = userId,
                CakeId = cakeId,
                Quantity = requestedQuantity,
                CustomMessage = (customMessage ?? string.Empty).Trim()
            });
        }
        else
        {
            var updatedQuantity = item.Quantity + requestedQuantity;
            if (updatedQuantity > cake.StockQuantity)
            {
                return Json(new { success = false, message = $"Only {cake.StockQuantity} item(s) available right now." });
            }

            item.Quantity = updatedQuantity;
            if (!string.IsNullOrWhiteSpace(customMessage))
            {
                item.CustomMessage = customMessage.Trim();
            }
        }

        await _db.SaveChangesAsync();

        var cartCount = await _db.CartItems.Where(c => c.UserId == userId).SumAsync(c => c.Quantity);
        var wishlistCount = await _db.WishlistItems.CountAsync(w => w.UserId == userId);
        return Json(new { success = true, cartCount, wishlistCount });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantity(int id, int quantity, string? customMessage = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var item = await _db.CartItems
            .Include(c => c.Cake)
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);

        if (item is not null)
        {
            var maxAllowed = item.Cake?.StockQuantity ?? 0;
            item.Quantity = Math.Min(Math.Max(1, quantity), Math.Max(1, maxAllowed));
            item.CustomMessage = (customMessage ?? string.Empty).Trim();
            await _db.SaveChangesAsync();
        }

        return RedirectToAction("Index", "Shop");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BuyNowFromCart(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var item = await _db.CartItems
            .Include(c => c.Cake)
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);

        if (item is null)
        {
            TempData["CartMessage"] = "Cart item not found.";
            return RedirectToAction(nameof(Index));
        }

        return RedirectToAction("Address", "Checkout");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateQuantityAjax(int id, int quantity, string? customMessage = null)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var item = await _db.CartItems
            .Include(c => c.Cake)
            .FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);

        if (item is not null)
        {
            var maxAllowed = item.Cake?.StockQuantity ?? 0;
            item.Quantity = Math.Min(Math.Max(1, quantity), Math.Max(1, maxAllowed));
            item.CustomMessage = (customMessage ?? string.Empty).Trim();
            await _db.SaveChangesAsync();
        }

        var cartCount = await _db.CartItems.Where(c => c.UserId == userId).SumAsync(c => c.Quantity);
        var wishlistCount = await _db.WishlistItems.CountAsync(w => w.UserId == userId);
        return Json(new { success = true, cartCount, wishlistCount });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
        if (item is not null)
        {
            _db.CartItems.Remove(item);
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAjax(int id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
        if (item is not null)
        {
            _db.CartItems.Remove(item);
            await _db.SaveChangesAsync();
        }

        var cartCount = await _db.CartItems.Where(c => c.UserId == userId).SumAsync(c => c.Quantity);
        var wishlistCount = await _db.WishlistItems.CountAsync(w => w.UserId == userId);
        return Json(new { success = true, cartCount, wishlistCount });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveFromWishlist(int wishlistId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var wishlistItem = await _db.WishlistItems.FirstOrDefaultAsync(w => w.Id == wishlistId && w.UserId == userId);
        if (wishlistItem is not null)
        {
            var cake = await _db.Cakes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == wishlistItem.CakeId);
            if (cake is null || !cake.IsInStock)
            {
                TempData["CartMessage"] = "This cake is currently out of stock.";
                return RedirectToAction("Index", "Wishlist");
            }

            var cartItem = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.CakeId == wishlistItem.CakeId);
            if (cartItem is null)
            {
                _db.CartItems.Add(new CartItem { UserId = userId, CakeId = wishlistItem.CakeId, Quantity = 1 });
            }
            else
            {
                if (cartItem.Quantity + 1 > cake.StockQuantity)
                {
                    TempData["CartMessage"] = $"Only {cake.StockQuantity} item(s) available right now.";
                    return RedirectToAction("Index", "Wishlist");
                }

                cartItem.Quantity += 1;
            }

            _db.WishlistItems.Remove(wishlistItem);
            await _db.SaveChangesAsync();
        }

        return RedirectToAction("Index", "Wishlist");
    }
}
