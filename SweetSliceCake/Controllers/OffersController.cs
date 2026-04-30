using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;
using SweetSliceCake.Services;

namespace SweetSliceCake.Controllers;

public class OffersController : Controller
{
    private readonly ApplicationDbContext _db;

    public OffersController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var now = DateTime.UtcNow;

        var offers = await _db.Offers
            .AsNoTracking()
            .ToListAsync();

        // SQLite cannot translate decimal ORDER BY, so sort on the client side.
        offers = offers
            .OrderByDescending(o => CouponRules.IsLive(o, now))
            .ThenByDescending(o => o.DiscountPercent)
            .ThenBy(o => o.EndsOn)
            .ToList();

        return View(offers);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ValidateCoupon(string couponCode, decimal subtotal)
    {
        var normalizedCoupon = (couponCode ?? string.Empty).Trim().ToUpperInvariant();
        var offer = await _db.Offers.FirstOrDefaultAsync(o =>
            o.IsActive && o.CouponCode == normalizedCoupon);

        if (offer is null)
        {
            TempData["CouponMessage"] = "Invalid or expired coupon code.";
            TempData["CouponDiscount"] = 0m;
        }
        else
        {
            var discount = Math.Round(subtotal * (offer.DiscountPercent / 100m), 2);
            TempData["CouponMessage"] = $"Coupon applied for {offer.ApplicableType}. You saved Rs. {discount}.";
            TempData["CouponDiscount"] = discount;
            TempData["CouponCode"] = offer.CouponCode;
        }

        return RedirectToAction(nameof(Index));
    }
}
