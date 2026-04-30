using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;

namespace SweetSliceCake.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
public class OffersController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public OffersController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetOffers()
    {
        var now = DateTime.UtcNow;
        var offers = await _db.Offers
            .AsNoTracking()
            .OrderByDescending(o => o.IsActive && o.StartsOn <= now && o.EndsOn >= now)
            .ThenByDescending(o => o.IsActive && o.StartsOn > now)
            .ThenByDescending(o => o.DiscountPercent)
            .Select(o => new
            {
                o.Id,
                o.Title,
                o.Description,
                o.CouponCode,
                o.ApplicableType,
                o.DiscountPercent,
                o.StartsOn,
                o.EndsOn,
                o.IsActive,
                IsLive = o.IsActive && o.StartsOn <= now && o.EndsOn >= now
            })
            .ToListAsync();

        return Ok(offers);
    }

    [HttpGet("{couponCode}/validate")]
    public async Task<IActionResult> ValidateCoupon(string couponCode, [FromQuery] decimal subtotal = 0m)
    {
        var normalizedCoupon = couponCode.Trim().ToUpperInvariant();
        var now = DateTime.UtcNow;
        var offer = await _db.Offers.FirstOrDefaultAsync(o =>
            o.IsActive && o.CouponCode == normalizedCoupon && o.StartsOn <= now && o.EndsOn >= now);

        if (offer is null)
        {
            return NotFound(new
            {
                valid = false,
                couponCode = normalizedCoupon,
                discount = 0m,
                message = "Invalid or expired coupon code."
            });
        }

        var discount = Math.Round(subtotal * (offer.DiscountPercent / 100m), 2);
        return Ok(new
        {
            valid = true,
            couponCode = offer.CouponCode,
            offer.Title,
            offer.ApplicableType,
            offer.DiscountPercent,
            discount,
            message = $"Coupon applied for {offer.ApplicableType}. You saved Rs. {discount:0.00}."
        });
    }
}
