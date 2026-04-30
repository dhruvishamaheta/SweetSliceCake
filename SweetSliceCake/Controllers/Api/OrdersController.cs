using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;
using SweetSliceCake.Models;
using SweetSliceCake.ViewModels;

namespace SweetSliceCake.Controllers.Api;

[ApiController]
[Route("api/orders")]
[Authorize]
public class OrdersController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public OrdersController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetMyOrders()
    {
        var userId = GetUserId();
        var orders = await _db.Orders
            .AsNoTracking()
            .Where(order => order.UserId == userId)
            .Include(order => order.Items)
            .OrderByDescending(order => order.OrderedOn)
            .Select(order => new
            {
                order.Id,
                order.OrderNumber,
                order.OrderedOn,
                order.ShippingAddress,
                order.PaymentMethod,
                order.Subtotal,
                order.Tax,
                order.DiscountAmount,
                order.Total,
                order.Status,
                Items = order.Items.Select(item => new
                {
                    item.Id,
                    item.CakeId,
                    item.CakeName,
                    item.UnitPrice,
                    item.Quantity,
                    item.CustomMessage
                })
            })
            .ToListAsync();

        return Ok(orders);
    }

    [HttpGet("{orderId:int}")]
    public async Task<IActionResult> GetOrderById(int orderId)
    {
        var userId = GetUserId();
        var order = await _db.Orders
            .AsNoTracking()
            .Where(order => order.Id == orderId && order.UserId == userId)
            .Include(order => order.Items)
            .FirstOrDefaultAsync();

        if (order is null)
        {
            return NotFound(new { message = "Order not found." });
        }

        return Ok(new
        {
            order.Id,
            order.OrderNumber,
            order.OrderedOn,
            order.ShippingAddress,
            order.PaymentMethod,
            order.Subtotal,
            order.Tax,
            order.DiscountAmount,
            order.Total,
            order.Status,
            Items = order.Items.Select(item => new
            {
                item.Id,
                item.CakeId,
                item.CakeName,
                item.UnitPrice,
                item.Quantity,
                item.CustomMessage
            })
        });
    }

    [HttpPost("checkout")]
    public async Task<IActionResult> Checkout([FromBody] CheckoutRequest request)
    {
        var userId = GetUserId();
        var user = await _db.Users.FirstAsync(u => u.Id == userId);
        var cartItems = await _db.CartItems
            .Where(item => item.UserId == userId)
            .Include(item => item.Cake)
            .ThenInclude(cake => cake!.FlavorCategory)
            .Include(item => item.Cake)
            .ThenInclude(cake => cake!.TypeCategory)
            .ToListAsync();

        if (!cartItems.Any())
        {
            return BadRequest(new { message = "Your cart is empty." });
        }

        var stockIssues = cartItems
            .Where(item => item.Cake is null || item.Cake.StockQuantity < item.Quantity)
            .Select(item => new
            {
                CakeName = item.Cake?.Name ?? "Cake",
                Available = item.Cake?.StockQuantity ?? 0
            })
            .ToList();

        if (stockIssues.Count > 0)
        {
            return BadRequest(new
            {
                message = "Stock changed for one or more items.",
                stockIssues
            });
        }

        var subtotal = cartItems.Sum(item => (item.Cake?.Price ?? 0m) * item.Quantity);
        var tax = Math.Round(subtotal * 0.05m, 2);
        var normalizedCoupon = string.IsNullOrWhiteSpace(request.CouponCode)
            ? string.Empty
            : request.CouponCode.Trim().ToUpperInvariant();
        var discount = await CalculateDiscountAsync(cartItems, normalizedCoupon);

        if (!string.IsNullOrWhiteSpace(normalizedCoupon) && discount == 0)
        {
            return BadRequest(new { message = "Invalid or expired coupon code." });
        }

        var order = new Order
        {
            UserId = userId,
            OrderNumber = $"SSC-{DateTime.UtcNow:yyyyMMddHHmmss}",
            OrderedOn = DateTime.UtcNow,
            ShippingAddress = string.IsNullOrWhiteSpace(request.Address) ? user.Address : request.Address.Trim(),
            PaymentMethod = string.IsNullOrWhiteSpace(request.PaymentMethod) ? "Cash on Delivery" : request.PaymentMethod.Trim(),
            Subtotal = subtotal,
            Tax = tax,
            DiscountAmount = discount,
            Total = subtotal + tax - discount,
            Status = "Placed"
        };

        foreach (var item in cartItems)
        {
            if (item.Cake is not null)
            {
                item.Cake.StockQuantity -= item.Quantity;
            }

            order.Items.Add(new OrderItem
            {
                CakeId = item.CakeId,
                CakeName = item.Cake?.Name ?? "Cake",
                UnitPrice = item.Cake?.Price ?? 0m,
                Quantity = item.Quantity,
                CustomMessage = item.CustomMessage
            });
        }

        _db.Orders.Add(order);
        _db.CartItems.RemoveRange(cartItems);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Order placed successfully.",
            order.Id,
            order.OrderNumber,
            order.OrderedOn,
            order.Subtotal,
            order.Tax,
            order.DiscountAmount,
            order.Total,
            order.Status
        });
    }

    private string GetUserId()
    {
        return User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
    }

    private async Task<decimal> CalculateDiscountAsync(List<CartItem> cartItems, string couponCode)
    {
        if (string.IsNullOrWhiteSpace(couponCode))
        {
            return 0;
        }

        var now = DateTime.UtcNow;
        var offer = await _db.Offers.FirstOrDefaultAsync(o =>
            o.IsActive && o.CouponCode == couponCode && o.StartsOn <= now && o.EndsOn >= now);

        if (offer is null)
        {
            return 0;
        }

        var eligibleSubtotal = cartItems
            .Where(item => IsEligibleForOffer(item.Cake, offer.ApplicableType))
            .Sum(item => (item.Cake?.Price ?? 0m) * item.Quantity);

        if (eligibleSubtotal <= 0)
        {
            return 0;
        }

        return Math.Round(eligibleSubtotal * (offer.DiscountPercent / 100m), 2);
    }

    private static bool IsEligibleForOffer(Cake? cake, string applicableType)
    {
        if (cake is null)
        {
            return false;
        }

        var normalizedScope = string.IsNullOrWhiteSpace(applicableType) ? "All Cakes" : applicableType.Trim();
        if (normalizedScope.Equals("All Cakes", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var typeName = cake.TypeCategory?.Name ?? string.Empty;
        var flavorName = cake.FlavorCategory?.Name ?? string.Empty;
        var cakeName = cake.Name ?? string.Empty;

        return normalizedScope switch
        {
            "Wedding Cakes" => typeName.Contains("Wedding", StringComparison.OrdinalIgnoreCase) || typeName.Contains("Bride", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Wedding", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Bride", StringComparison.OrdinalIgnoreCase),
            "Birthday Cakes" => typeName.Contains("Birthday", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Birthday", StringComparison.OrdinalIgnoreCase),
            "Chocolate Cakes" => flavorName.Contains("Chocolate", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Chocolate", StringComparison.OrdinalIgnoreCase),
            "Cupcakes" => typeName.Contains("Cupcake", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Cupcake", StringComparison.OrdinalIgnoreCase),
            _ => typeName.Equals(normalizedScope, StringComparison.OrdinalIgnoreCase) || typeName.Contains(normalizedScope, StringComparison.OrdinalIgnoreCase)
        };
    }
}
