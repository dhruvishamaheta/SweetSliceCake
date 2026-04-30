using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;
using SweetSliceCake.Data;
using SweetSliceCake.Models;

namespace SweetSliceCake.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _db;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext db)
        {
            _logger = logger;
            _db = db;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.FeaturedCakes = await _db.Cakes
                .Include(c => c.FlavorCategory)
                .Include(c => c.TypeCategory)
                .OrderByDescending(c => c.PopularityScore)
                .Take(8)
                .ToListAsync();

            ViewBag.ActiveOffers = await _db.Offers
                .Where(o => o.IsActive && o.StartsOn <= DateTime.UtcNow && o.EndsOn >= DateTime.UtcNow)
                .ToListAsync();

            return View();
        }

        public IActionResult About()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
