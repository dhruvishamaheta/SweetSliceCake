using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;
using SweetSliceCake.Models;

namespace SweetSliceCake.Controllers.Api;

[ApiController]
[Route("api/[controller]")]
public class CakesController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private const int DefaultPageSize = 12;

    public CakesController(ApplicationDbContext db)
    {
        _db = db;
    }

    [HttpGet]
    public async Task<IActionResult> GetCakes(
        [FromQuery] string search = "",
        [FromQuery] string flavor = "",
        [FromQuery] string type = "",
        [FromQuery] string sort = "popularity",
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = DefaultPageSize)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Cakes
            .AsNoTracking()
            .Include(c => c.FlavorCategory)
            .Include(c => c.TypeCategory)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(c =>
                c.Name.Contains(search) ||
                c.Description.Contains(search) ||
                (c.FlavorCategory != null && c.FlavorCategory.Name.Contains(search)) ||
                (c.TypeCategory != null && c.TypeCategory.Name.Contains(search)));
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
        var results = sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Description,
                c.Price,
                c.ImageUrl,
                c.StockQuantity,
                c.LowStockThreshold,
                c.IsOffer,
                c.IsNewArrival,
                c.PopularityScore,
                Flavor = c.FlavorCategory?.Name ?? string.Empty,
                Type = c.TypeCategory?.Name ?? string.Empty
            })
            .ToList();

        return Ok(new
        {
            page,
            pageSize,
            totalItems,
            totalPages = (int)Math.Ceiling(totalItems / (double)pageSize),
            items = results
        });
    }

    [HttpGet("{id:int}")]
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
