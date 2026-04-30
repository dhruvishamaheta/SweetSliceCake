using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Http;
using System.Security.Claims;
using SweetSliceCake.Data;
using SweetSliceCake.Models;
using SweetSliceCake.Services;
using SweetSliceCake.ViewModels;

namespace SweetSliceCake.Controllers;

public class ShopController : Controller
{
    private readonly ApplicationDbContext _db;
    private const int PageSize = 12;

    public ShopController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(string search = "", string flavor = "", string type = "", string sort = "popularity", int page = 1, string coupon = "")
    {
        if (!string.IsNullOrWhiteSpace(coupon))
        {
            var normalizedCoupon = coupon.Trim().ToUpperInvariant();
            var validOffer = await _db.Offers.AsNoTracking().AnyAsync(o =>
                o.IsActive && o.CouponCode == normalizedCoupon);

            if (validOffer)
            {
                HttpContext.Session.SetString("AutoCouponCode", normalizedCoupon);
            }
        }

        var appliedCouponCode = HttpContext.Session.GetString("AutoCouponCode") ?? string.Empty;

        var query = _db.Cakes
            .Include(c => c.FlavorCategory)
            .Include(c => c.TypeCategory)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(c =>
                c.Name.Contains(search) ||
                c.FlavorCategory!.Name.Contains(search) ||
                c.TypeCategory!.Name.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(flavor))
        {
            query = ApplyFlavorFilter(query, flavor.Trim());
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            query = ApplyTypeFilter(query, type.Trim());
        }

        var filteredCakes = await query.AsNoTracking().ToListAsync();

        // Show at most 5 products per type on the shop page.
        var cappedCakes = filteredCakes
            .GroupBy(c => new { c.TypeCategoryId, c.FlavorCategoryId })
            .SelectMany(g => ApplySort(g, sort).Take(5))
            .ToList();

        var finalCakes = ApplySort(cappedCakes, sort).ToList();
        var totalItems = finalCakes.Count;
        var cakes = finalCakes
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToList();

        var appliedOffer = string.IsNullOrWhiteSpace(appliedCouponCode)
            ? null
            : await _db.Offers.AsNoTracking().FirstOrDefaultAsync(o =>
                o.IsActive && o.CouponCode == appliedCouponCode);

        var discountedCakeIds = new HashSet<int>(CouponRules.GetEligibleCakeIds(cakes, appliedOffer));
        var appliedCouponPercent = appliedOffer?.DiscountPercent ?? 0m;

        var cakeIds = cakes.Select(c => c.Id).ToList();
        var ratingAggregates = cakeIds.Count == 0
            ? new Dictionary<int, (double Average, int Count)>()
            : await _db.Reviews
                .AsNoTracking()
                .Where(r => r.IsApproved && cakeIds.Contains(r.CakeId))
                .GroupBy(r => r.CakeId)
                .Select(g => new
                {
                    CakeId = g.Key,
                    Average = g.Average(x => x.Rating),
                    Count = g.Count()
                })
                .ToDictionaryAsync(x => x.CakeId, x => (x.Average, x.Count));

        var reviewSummaries = cakes.ToDictionary(
            c => c.Id,
            c => new CakeReviewSummaryViewModel
            {
                CakeId = c.Id,
                AverageRating = 0,
                TotalReviews = 0
            });

        foreach (var aggregate in ratingAggregates)
        {
            reviewSummaries[aggregate.Key] = new CakeReviewSummaryViewModel
            {
                CakeId = aggregate.Key,
                AverageRating = Math.Round(aggregate.Value.Average, 1),
                TotalReviews = aggregate.Value.Count
            };
        }

        var wishlistedCakeIds = new HashSet<int>();
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrWhiteSpace(userId))
        {
            var wishlistedIds = await _db.WishlistItems
                .Where(w => w.UserId == userId)
                .Select(w => w.CakeId)
                .ToListAsync();

            wishlistedCakeIds = new HashSet<int>(wishlistedIds);
        }

        var vm = new ShopIndexViewModel
        {
            Cakes = cakes,
            WishlistedCakeIds = wishlistedCakeIds,
            Flavors = await _db.Categories.Where(c => c.Group == "Flavor").OrderBy(c => c.Name).ToListAsync(),
            Types = await _db.Categories.Where(c => c.Group == "Type").OrderBy(c => c.Name).ToListAsync(),
            Search = search,
            Flavor = flavor,
            Type = type,
            Sort = sort,
            AppliedCouponCode = appliedCouponCode,
            AppliedCouponScope = appliedOffer?.ApplicableType ?? string.Empty,
            AppliedCouponPercent = appliedCouponPercent,
            DiscountedCakeIds = discountedCakeIds,
            ReviewSummaries = reviewSummaries,
            Page = page,
            TotalPages = (int)Math.Ceiling(totalItems / (double)PageSize)
        };

        return View(vm);
    }

    private static IEnumerable<Cake> ApplySort(IEnumerable<Cake> source, string sort)
    {
        return sort switch
        {
            "price_asc" => source.OrderBy(c => c.Price),
            "price_desc" => source.OrderByDescending(c => c.Price),
            "new" => source.OrderByDescending(c => c.IsNewArrival).ThenByDescending(c => c.Id),
            "offers" => source.OrderByDescending(c => c.IsOffer).ThenByDescending(c => c.PopularityScore).ThenByDescending(c => c.Id),
            _ => source.OrderByDescending(c => c.PopularityScore)
        };
    }

    private static IQueryable<Cake> ApplyFlavorFilter(IQueryable<Cake> query, string flavorFilter)
    {
        return flavorFilter switch
        {
            "Chocolate Cakes" => query.Where(c =>
                (c.FlavorCategory != null && c.FlavorCategory.Name.Contains("Chocolate")) ||
                (c.Name ?? string.Empty).Contains("Chocolate")),
            _ => query.Where(c =>
                (c.FlavorCategory != null &&
                    (c.FlavorCategory.Name == flavorFilter || c.FlavorCategory.Name.Contains(flavorFilter))) ||
                (c.Name ?? string.Empty).Contains(flavorFilter))
        };
    }

    private static IQueryable<Cake> ApplyTypeFilter(IQueryable<Cake> query, string typeFilter)
    {
        return typeFilter switch
        {
            "Wedding Cakes" => query.Where(c =>
                (c.TypeCategory != null &&
                    (c.TypeCategory.Name.Contains("Wedding") || c.TypeCategory.Name.Contains("Bride"))) ||
                (c.Name ?? string.Empty).Contains("Wedding") ||
                (c.Name ?? string.Empty).Contains("Bride")),
            "Birthday Cakes" => query.Where(c =>
                (c.TypeCategory != null && c.TypeCategory.Name.Contains("Birthday")) ||
                (c.Name ?? string.Empty).Contains("Birthday")),
            "Chocolate Cakes" => query.Where(c =>
                (c.FlavorCategory != null && c.FlavorCategory.Name.Contains("Chocolate")) ||
                (c.Name ?? string.Empty).Contains("Chocolate")),
            _ => query.Where(c =>
                (c.TypeCategory != null &&
                    (c.TypeCategory.Name == typeFilter || c.TypeCategory.Name.Contains(typeFilter))) ||
                (c.Name ?? string.Empty).Contains(typeFilter))
        };
    }
}
