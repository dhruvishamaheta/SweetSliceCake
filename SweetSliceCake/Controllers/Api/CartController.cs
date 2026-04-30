using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;
using SweetSliceCake.Models;
using SweetSliceCake.ViewModels;

namespace SweetSliceCake.Controllers.Api;

[ApiController]
[Route("api/cart")]
[Authorize]
public class CartController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public CartController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetCart()
    {
        var userId = GetUserId();
        var items = await LoadCartItemsAsync(userId);
        return Ok(BuildCartResponse(items));
    }

    [HttpPost("items")]
    public async Task<IActionResult> AddItem([FromBody] CartItemUpsertRequest request)
    {
        var userId = GetUserId();
        var cake = await _db.Cakes.AsNoTracking().FirstOrDefaultAsync(c => c.Id == request.CakeId);
        if (cake is null || !cake.IsInStock)
        {
            return BadRequest(new { message = "This cake is currently out of stock." });
        }

        var requestedQuantity = Math.Max(1, request.Quantity);
        var cartItem = await _db.CartItems.FirstOrDefaultAsync(item => item.UserId == userId && item.CakeId == request.CakeId);

        if (cartItem is null)
        {
            if (requestedQuantity > cake.StockQuantity)
            {
                return BadRequest(new { message = $"Only {cake.StockQuantity} item(s) available right now." });
            }

            _db.CartItems.Add(new CartItem
            {
                UserId = userId,
                CakeId = request.CakeId,
                Quantity = requestedQuantity,
                CustomMessage = request.CustomMessage.Trim()
            });
        }
        else
        {
            var updatedQuantity = cartItem.Quantity + requestedQuantity;
            if (updatedQuantity > cake.StockQuantity)
            {
                return BadRequest(new { message = $"Only {cake.StockQuantity} item(s) available right now." });
            }

            cartItem.Quantity = updatedQuantity;
            if (!string.IsNullOrWhiteSpace(request.CustomMessage))
            {
                cartItem.CustomMessage = request.CustomMessage.Trim();
            }
        }

        await _db.SaveChangesAsync();
        return Ok(BuildCartResponse(await LoadCartItemsAsync(userId)));
    }

    [HttpPut("items/{id:int}")]
    public async Task<IActionResult> UpdateItem(int id, [FromBody] CartItemUpsertRequest request)
    {
        var userId = GetUserId();
        var item = await _db.CartItems.Include(c => c.Cake).FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
        if (item is null)
        {
            return NotFound(new { message = "Cart item not found." });
        }

        var maxAllowed = item.Cake?.StockQuantity ?? 0;
        item.Quantity = Math.Min(Math.Max(1, request.Quantity), Math.Max(1, maxAllowed));
        item.CustomMessage = request.CustomMessage.Trim();
        await _db.SaveChangesAsync();

        return Ok(BuildCartResponse(await LoadCartItemsAsync(userId)));
    }

    [HttpDelete("items/{id:int}")]
    public async Task<IActionResult> RemoveItem(int id)
    {
        var userId = GetUserId();
        var item = await _db.CartItems.FirstOrDefaultAsync(c => c.Id == id && c.UserId == userId);
        if (item is null)
        {
            return NotFound(new { message = "Cart item not found." });
        }

        _db.CartItems.Remove(item);
        await _db.SaveChangesAsync();
        return Ok(BuildCartResponse(await LoadCartItemsAsync(userId)));
    }

    private string GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    }

    private async Task<List<CartItem>> LoadCartItemsAsync(string userId)
    {
        return await _db.CartItems
            .Where(item => item.UserId == userId)
            .Include(item => item.Cake)
            .ThenInclude(cake => cake!.FlavorCategory)
            .Include(item => item.Cake)
            .ThenInclude(cake => cake!.TypeCategory)
            .ToListAsync();
    }

    private static object BuildCartResponse(List<CartItem> items)
    {
        var subtotal = items.Sum(item => (item.Cake?.Price ?? 0m) * item.Quantity);
        var tax = Math.Round(subtotal * 0.05m, 2);

        return new
        {
            items = items.Select(item => new
            {
                item.Id,
                item.CakeId,
                item.Quantity,
                item.CustomMessage,
                item.Cake?.Name,
                item.Cake?.ImageUrl,
                item.Cake?.Price,
                Flavor = item.Cake?.FlavorCategory?.Name ?? string.Empty,
                Type = item.Cake?.TypeCategory?.Name ?? string.Empty,
                item.Cake?.StockQuantity
            }),
            subtotal,
            tax,
            total = subtotal + tax
        };
    }
}
