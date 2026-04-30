using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;
using SweetSliceCake.Models;

namespace SweetSliceCake.Controllers.Api;

[ApiController]
[Route("api/catalog")]
public class CatalogController : ControllerBase
{
    private readonly ApplicationDbContext _db;

    public CatalogController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet("categories")]
    public async Task<IActionResult> GetCategories([FromQuery] string? group = null)
    {
        var query = _db.Categories.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(group))
        {
            query = query.Where(category => category.Group == group);
        }

        var categories = await query
            .OrderBy(category => category.Group)
            .ThenBy(category => category.Name)
            .Select(category => new
            {
                category.Id,
                category.Name,
                category.Group
            })
            .ToListAsync();

        return Ok(categories);
    }

    [HttpGet("cakes")]
    public async Task<IActionResult> GetCakes(
        [FromQuery] string search = "",
        [FromQuery] string flavor = "",
        [FromQuery] string type = "",
        [FromQuery] string sort = "popularity",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Cakes
            .AsNoTracking()
            .Include(cake => cake.FlavorCategory)
            .Include(cake => cake.TypeCategory)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(cake =>
                cake.Name.Contains(search) ||
                cake.Description.Contains(search) ||
                (cake.FlavorCategory != null && cake.FlavorCategory.Name.Contains(search)) ||
                (cake.TypeCategory != null && cake.TypeCategory.Name.Contains(search)));
        }

        if (!string.IsNullOrWhiteSpace(flavor))
        {
            query = query.Where(cake => MatchesFilter(cake, flavor, true));
        }

        if (!string.IsNullOrWhiteSpace(type))
        {
            query = query.Where(cake => MatchesFilter(cake, type, false));
        }

        var cakes = await query.ToListAsync();
        var sorted = ApplySort(cakes, sort).ToList();
        var totalItems = sorted.Count;

        var items = sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(cake => new
            {
                cake.Id,
                cake.Name,
                cake.Description,
                cake.Price,
                cake.ImageUrl,
                cake.StockQuantity,
                cake.LowStockThreshold,
                cake.IsOffer,
                cake.IsNewArrival,
                cake.PopularityScore,
                Flavor = cake.FlavorCategory?.Name ?? string.Empty,
                Type = cake.TypeCategory?.Name ?? string.Empty
            })
            .ToList();

        return Ok(new
        {
            page,
            pageSize,
            totalItems,
            totalPages = (int)Math.Ceiling(totalItems / (double)pageSize),
            items
        });
    }

    [HttpGet("cakes/{id:int}")]
    public async Task<IActionResult> GetCakeById(int id)
    {
        var cake = await _db.Cakes
            .AsNoTracking()
            .Include(c => c.FlavorCategory)
            .Include(c => c.TypeCategory)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (cake is null)
        {
            return NotFound(new { message = "Cake not found." });
        }

        return Ok(new
        {
            cake.Id,
            cake.Name,
            cake.Description,
            cake.Price,
            cake.ImageUrl,
            cake.StockQuantity,
            cake.LowStockThreshold,
            cake.IsOffer,
            cake.IsNewArrival,
            cake.PopularityScore,
            Flavor = cake.FlavorCategory?.Name ?? string.Empty,
            Type = cake.TypeCategory?.Name ?? string.Empty
        });
    }

    [HttpGet("offers")]
    public async Task<IActionResult> GetOffers()
    {
        var now = DateTime.UtcNow;
        var offers = await _db.Offers
            .AsNoTracking()
            .OrderByDescending(offer => offer.IsActive && offer.StartsOn <= now && offer.EndsOn >= now)
            .ThenByDescending(offer => offer.IsActive && offer.StartsOn > now)
            .ThenByDescending(offer => offer.DiscountPercent)
            .Select(offer => new
            {
                offer.Id,
                offer.Title,
                offer.Description,
                offer.CouponCode,
                offer.ApplicableType,
                offer.DiscountPercent,
                offer.StartsOn,
                offer.EndsOn,
                offer.IsActive,
                IsLive = offer.IsActive && offer.StartsOn <= now && offer.EndsOn >= now
            })
            .ToListAsync();

        return Ok(offers);
    }

    private static IEnumerable<Cake> ApplySort(IEnumerable<Cake> source, string sort)
    {
        return sort switch
        {
            "price_asc" => source.OrderBy(cake => cake.Price),
            "price_desc" => source.OrderByDescending(cake => cake.Price),
            "new" => source.OrderByDescending(cake => cake.IsNewArrival).ThenByDescending(cake => cake.Id),
            "offers" => source.OrderByDescending(cake => cake.IsOffer).ThenByDescending(cake => cake.PopularityScore).ThenByDescending(cake => cake.Id),
            _ => source.OrderByDescending(cake => cake.PopularityScore)
        };
    }

    private static bool MatchesFilter(Cake cake, string filterValue, bool isFlavor)
    {
        var normalizedFilter = filterValue.Trim();
        var flavorName = cake.FlavorCategory?.Name ?? string.Empty;
        var typeName = cake.TypeCategory?.Name ?? string.Empty;
        var cakeName = cake.Name ?? string.Empty;

        if (isFlavor)
        {
            return normalizedFilter switch
            {
                "Chocolate Cakes" => flavorName.Contains("Chocolate", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Chocolate", StringComparison.OrdinalIgnoreCase),
                _ => flavorName.Equals(normalizedFilter, StringComparison.OrdinalIgnoreCase) || flavorName.Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase) || cakeName.Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase)
            };
        }

        return normalizedFilter switch
        {
            "Wedding Cakes" => typeName.Contains("Wedding", StringComparison.OrdinalIgnoreCase) || typeName.Contains("Bride", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Wedding", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Bride", StringComparison.OrdinalIgnoreCase),
            "Birthday Cakes" => typeName.Contains("Birthday", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Birthday", StringComparison.OrdinalIgnoreCase),
            "Chocolate Cakes" => flavorName.Contains("Chocolate", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Chocolate", StringComparison.OrdinalIgnoreCase),
            _ => typeName.Equals(normalizedFilter, StringComparison.OrdinalIgnoreCase) || typeName.Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase) || cakeName.Contains(normalizedFilter, StringComparison.OrdinalIgnoreCase)
        };
    }
}
