using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;
using System.Security.Claims;
using System.Text;
using SweetSliceCake.Data;
using SweetSliceCake.Models;
using SweetSliceCake.ViewModels;

namespace SweetSliceCake.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private const int PageSize = 10;

    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public AdminController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _db = db;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<IActionResult> Index()
    {
        var orders = await _db.Orders.Include(o => o.User).Include(o => o.Items).AsNoTracking().ToListAsync();
        
        var topCakes = await _db.OrderItems.AsNoTracking()
            .GroupBy(i => i.CakeName)
            .Select(g => new TopCakeViewModel
            {
                Name = g.Key,
                Quantity = g.Sum(x => x.Quantity)
            })
            .OrderByDescending(x => x.Quantity)
            .Take(5)
            .ToListAsync();

        var monthly = orders
            .GroupBy(o => new { o.OrderedOn.Year, o.OrderedOn.Month })
            .Select(g => new SalesPointViewModel
            {
                Label = $"{g.Key.Year}-{g.Key.Month:00}",
                Total = g.Sum(x => x.Total)
            })
            .OrderBy(x => x.Label)
            .ToList();

        var activeUserIds = orders
            .Where(o => o.OrderedOn >= DateTime.UtcNow.AddDays(-30))
            .Select(o => o.UserId)
            .Distinct()
            .Count();

        var pendingOrdersCount = orders.Count(o => o.Status != "Delivered" && o.Status != "Cancelled");

        var categoryCounts = await _db.Cakes.AsNoTracking()
            .Include(c => c.TypeCategory)
            .GroupBy(c => c.TypeCategory!.Name)
            .Select(g => new { Category = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToListAsync();

        var lowStockAlerts = await _db.Cakes
            .AsNoTracking()
            .Where(c => c.StockQuantity > 0 && c.StockQuantity <= c.LowStockThreshold)
            .OrderBy(c => c.StockQuantity)
            .ThenBy(c => c.Name)
            .Take(8)
            .Select(c => new LowStockAlertItemViewModel
            {
                CakeId = c.Id,
                Name = c.Name,
                StockQuantity = c.StockQuantity,
                LowStockThreshold = c.LowStockThreshold
            })
            .ToListAsync();

        var vm = new AdminDashboardViewModel
        {
            TotalOrders = orders.Count,
            TotalRevenue = orders.Sum(o => o.Total),
            TotalUsers = await _userManager.Users.CountAsync(),
            TotalProducts = await _db.Cakes.CountAsync(),
            ActiveOffers = await _db.Offers.CountAsync(o => o.IsActive && o.EndsOn >= DateTime.UtcNow),
            PendingQueries = await _db.ContactMessages.CountAsync(c => !c.IsResolved),
            PendingOrders = pendingOrdersCount,
            ActiveUsers = activeUserIds,
            PendingReviews = await _db.Reviews.CountAsync(r => !r.IsApproved),
            LowStockItems = await _db.Cakes.CountAsync(c => c.StockQuantity > 0 && c.StockQuantity <= c.LowStockThreshold),
            RecentOrders = orders.OrderByDescending(o => o.OrderedOn).Take(8).ToList(),
            SalesLabels = monthly.Select(x => x.Label).ToList(),
            SalesValues = monthly.Select(x => x.Total).ToList(),
            TopCakeLabels = topCakes.Select(x => x.Name).ToList(),
            TopCakeQuantities = topCakes.Select(x => x.Quantity).ToList(),
            CategoryLabels = categoryCounts.Select(x => x.Category).ToList(),
            CategoryProductCounts = categoryCounts.Select(x => x.Count).ToList(),
            LowStockAlerts = lowStockAlerts
        };

        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> CategoryDistributionData()
    {
        var categoryCounts = await _db.Cakes.AsNoTracking()
            .Include(c => c.TypeCategory)
            .GroupBy(c => c.TypeCategory!.Name)
            .Select(g => new { Category = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToListAsync();

        return Json(new
        {
            labels = categoryCounts.Select(x => x.Category).ToList(),
            values = categoryCounts.Select(x => x.Count).ToList(),
            updatedAt = DateTime.Now.ToString("hh:mm:ss tt", CultureInfo.InvariantCulture)
        });
    }

    public async Task<IActionResult> Users(string search = "", string roleFilter = "", int page = 1)
    {
        page = NormalizePage(page);

        var baseUsers = _userManager.Users.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            baseUsers = baseUsers.Where(u =>
                u.FullName.Contains(search) ||
                (u.Email ?? string.Empty).Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(roleFilter))
        {
            var userIdsForRole = await (
                from ur in _db.UserRoles
                join r in _db.Roles on ur.RoleId equals r.Id
                where r.Name == roleFilter
                select ur.UserId).ToListAsync();

            baseUsers = baseUsers.Where(u => userIdsForRole.Contains(u.Id));
        }

        var totalUsers = await baseUsers.CountAsync();
        var totalPages = TotalPages(totalUsers, PageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var users = await baseUsers
            .OrderBy(u => u.FullName)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        var rows = new List<AdminUserRowViewModel>();
        foreach (var user in users)
        {
            var roles = await _userManager.GetRolesAsync(user);
            rows.Add(new AdminUserRowViewModel
            {
                Id = user.Id,
                FullName = user.FullName,
                Email = user.Email ?? string.Empty,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                Address = user.Address,
                Role = roles.FirstOrDefault() ?? "Customer"
            });
        }

        return View(new AdminUsersViewModel
        {
            Users = rows,
            Search = search,
            RoleFilter = roleFilter,
            Page = page,
            TotalPages = totalPages,
            TotalUsers = totalUsers
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveUser(AdminUserSaveInput input)
    {
        if (string.IsNullOrWhiteSpace(input.Email) || string.IsNullOrWhiteSpace(input.FullName))
        {
            TempData["AdminError"] = "Name and email are required.";
            return RedirectToAction(nameof(Users));
        }

        var selectedRole = string.IsNullOrWhiteSpace(input.Role) ? "Customer" : input.Role;
        if (!await _roleManager.RoleExistsAsync(selectedRole))
        {
            await _roleManager.CreateAsync(new IdentityRole(selectedRole));
        }

        if (string.IsNullOrWhiteSpace(input.Id))
        {
            if (string.IsNullOrWhiteSpace(input.Password) || input.Password.Length < 6)
            {
                TempData["AdminError"] = "Password with minimum 6 characters is required for new users.";
                return RedirectToAction(nameof(Users));
            }

            var user = new ApplicationUser
            {
                UserName = input.Email,
                Email = input.Email,
                FullName = input.FullName,
                PhoneNumber = input.PhoneNumber,
                Address = input.Address
            };

            var createResult = await _userManager.CreateAsync(user, input.Password);
            if (!createResult.Succeeded)
            {
                TempData["AdminError"] = string.Join(" ", createResult.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Users));
            }

            await _userManager.AddToRoleAsync(user, selectedRole);
            TempData["AdminSuccess"] = "User created successfully.";
            return RedirectToAction(nameof(Users));
        }

        var existing = await _userManager.FindByIdAsync(input.Id);
        if (existing is null)
        {
            TempData["AdminError"] = "User not found.";
            return RedirectToAction(nameof(Users));
        }

        existing.FullName = input.FullName;
        existing.Email = input.Email;
        existing.UserName = input.Email;
        existing.PhoneNumber = input.PhoneNumber;
        existing.Address = input.Address;

        var updateResult = await _userManager.UpdateAsync(existing);
        if (!updateResult.Succeeded)
        {
            TempData["AdminError"] = string.Join(" ", updateResult.Errors.Select(e => e.Description));
            return RedirectToAction(nameof(Users));
        }

        var currentRoles = await _userManager.GetRolesAsync(existing);
        if (currentRoles.Any())
        {
            await _userManager.RemoveFromRolesAsync(existing, currentRoles);
        }

        await _userManager.AddToRoleAsync(existing, selectedRole);
        TempData["AdminSuccess"] = "User updated successfully.";
        return RedirectToAction(nameof(Users));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteUser(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return RedirectToAction(nameof(Users));
        }

        var currentUserId = _userManager.GetUserId(User);
        if (currentUserId == id)
        {
            TempData["AdminError"] = "You cannot delete your own admin account.";
            return RedirectToAction(nameof(Users));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is not null)
        {
            await _userManager.DeleteAsync(user);
            TempData["AdminSuccess"] = "User deleted.";
        }

        return RedirectToAction(nameof(Users));
    }

    public async Task<IActionResult> Queries(string search = "", bool pendingOnly = false, int page = 1)
    {
        page = NormalizePage(page);

        var query = _db.ContactMessages.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(q =>
                q.Name.Contains(search) ||
                q.Email.Contains(search) ||
                q.Message.Contains(search));
        }

        if (pendingOnly)
        {
            query = query.Where(q => !q.IsResolved);
        }

        var totalItems = await query.CountAsync();
        var totalPages = TotalPages(totalItems, PageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var items = await query
            .OrderBy(q => q.IsResolved)
            .ThenByDescending(q => q.SentOn)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return View(new AdminQueriesViewModel
        {
            Queries = items,
            Search = search,
            PendingOnly = pendingOnly,
            Page = page,
            TotalPages = totalPages,
            TotalItems = totalItems
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReplyQuery(int id, string replyMessage)
    {
        var query = await _db.ContactMessages.FindAsync(id);
        if (query is null)
        {
            return RedirectToAction(nameof(Queries));
        }

        if (string.IsNullOrWhiteSpace(replyMessage))
        {
            TempData["AdminError"] = "Reply cannot be empty.";
            return RedirectToAction(nameof(Queries));
        }

        query.AdminReply = replyMessage.Trim();
        query.RepliedOn = DateTime.UtcNow;
        query.IsResolved = true;

        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = "Reply saved successfully.";
        return RedirectToAction(nameof(Queries));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteQuery(int id)
    {
        var query = await _db.ContactMessages.FindAsync(id);
        if (query is not null)
        {
            _db.ContactMessages.Remove(query);
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Queries));
    }

    public async Task<IActionResult> Products(string search = "", int? categoryId = null, int? typeId = null, int page = 1)
    {
        page = NormalizePage(page);

        var productQuery = _db.Cakes
            .Include(c => c.FlavorCategory)
            .Include(c => c.TypeCategory)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            productQuery = productQuery.Where(c =>
                c.Name.Contains(search) ||
                c.Description.Contains(search));
        }

        if (categoryId.HasValue)
        {
            productQuery = productQuery.Where(c => c.TypeCategoryId == categoryId.Value);
        }

        if (typeId.HasValue)
        {
            productQuery = productQuery.Where(c => c.FlavorCategoryId == typeId.Value);
        }

        var totalItems = await productQuery.CountAsync();
        var totalPages = TotalPages(totalItems, PageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var products = await productQuery
            .OrderByDescending(c => c.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        var categories = await _db.Categories
            .Where(c => c.Group == "Type")
            .OrderBy(c => c.Name)
            .ToListAsync();

        var types = await _db.Categories
            .Where(c => c.Group == "Flavor")
            .OrderBy(c => c.Name)
            .ToListAsync();

        return View(new AdminProductsViewModel
        {
            Products = products,
            Categories = categories,
            Types = types,
            Search = search,
            CategoryId = categoryId,
            TypeId = typeId,
            Page = page,
            TotalPages = totalPages,
            TotalItems = totalItems
        });
    }

    public async Task<IActionResult> Cakes()
    {
        return RedirectToAction(nameof(Products));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProduct(Cake cake)
    {
        if (string.IsNullOrWhiteSpace(cake.Name) || cake.Price <= 0)
        {
            TempData["AdminError"] = "Product name and valid price are required.";
            return RedirectToAction(nameof(Products));
        }

        if (cake.StockQuantity < 0)
        {
            TempData["AdminError"] = "Stock quantity cannot be negative.";
            return RedirectToAction(nameof(Products));
        }

        if (cake.LowStockThreshold < 0)
        {
            TempData["AdminError"] = "Low stock threshold cannot be negative.";
            return RedirectToAction(nameof(Products));
        }

        var flavorExists = await _db.Categories.AnyAsync(c => c.Id == cake.FlavorCategoryId && c.Group == "Flavor");
        var typeExists = await _db.Categories.AnyAsync(c => c.Id == cake.TypeCategoryId && c.Group == "Type");
        if (!flavorExists || !typeExists)
        {
            TempData["AdminError"] = "Please select valid flavor and type categories.";
            return RedirectToAction(nameof(Products));
        }

        cake.Name = cake.Name.Trim();
        cake.Description = (cake.Description ?? string.Empty).Trim();
        cake.ImageUrl = (cake.ImageUrl ?? string.Empty).Trim();
        cake.PopularityScore = Math.Max(0, cake.PopularityScore);

        if (cake.Id == 0)
        {
            _db.Cakes.Add(cake);
            TempData["AdminSuccess"] = "Product created successfully.";
        }
        else
        {
            var existing = await _db.Cakes.FindAsync(cake.Id);
            if (existing is null)
            {
                TempData["AdminError"] = "Product not found.";
                return RedirectToAction(nameof(Products));
            }

            existing.Name = cake.Name;
            existing.Description = cake.Description;
            existing.Price = cake.Price;
            existing.ImageUrl = cake.ImageUrl;
            existing.FlavorCategoryId = cake.FlavorCategoryId;
            existing.TypeCategoryId = cake.TypeCategoryId;
            existing.IsOffer = cake.IsOffer;
            existing.IsNewArrival = cake.IsNewArrival;
            existing.PopularityScore = cake.PopularityScore;
            existing.StockQuantity = cake.StockQuantity;
            existing.LowStockThreshold = cake.LowStockThreshold;
            TempData["AdminSuccess"] = "Product updated successfully.";
        }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Products));
    }

    public async Task<IActionResult> Stock(string search = "", bool lowOnly = false, int page = 1)
    {
        page = NormalizePage(page);

        var query = _db.Cakes
            .AsNoTracking()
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

        if (lowOnly)
        {
            query = query.Where(c => c.StockQuantity > 0 && c.StockQuantity <= c.LowStockThreshold);
        }

        var totalItems = await query.CountAsync();
        var totalPages = TotalPages(totalItems, PageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var items = await query
            .OrderBy(c => c.StockQuantity)
            .ThenBy(c => c.Name)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .Select(c => new AdminStockRowViewModel
            {
                CakeId = c.Id,
                Name = c.Name,
                Flavour = c.FlavorCategory != null ? c.FlavorCategory.Name : string.Empty,
                Type = c.TypeCategory != null ? c.TypeCategory.Name : string.Empty,
                Price = c.Price,
                StockQuantity = c.StockQuantity,
                LowStockThreshold = c.LowStockThreshold,
                IsInStock = c.StockQuantity > 0
            })
            .ToListAsync();

        return View(new AdminStockViewModel
        {
            Items = items,
            Search = search,
            LowOnly = lowOnly,
            Page = page,
            TotalPages = totalPages,
            TotalItems = totalItems
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveStock(int cakeId, int stockQuantity, int lowStockThreshold)
    {
        var cake = await _db.Cakes.FindAsync(cakeId);
        if (cake is null)
        {
            TempData["AdminError"] = "Product not found.";
            return RedirectToAction(nameof(Stock));
        }

        if (stockQuantity < 0 || lowStockThreshold < 0)
        {
            TempData["AdminError"] = "Stock quantity and threshold must be zero or greater.";
            return RedirectToAction(nameof(Stock));
        }

        cake.StockQuantity = stockQuantity;
        cake.LowStockThreshold = lowStockThreshold;
        await _db.SaveChangesAsync();

        TempData["AdminSuccess"] = "Stock updated successfully.";
        return RedirectToAction(nameof(Stock));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AdjustStock(int cakeId, int delta)
    {
        var cake = await _db.Cakes.FindAsync(cakeId);
        if (cake is null)
        {
            TempData["AdminError"] = "Product not found.";
            return RedirectToAction(nameof(Stock));
        }

        var nextValue = cake.StockQuantity + delta;
        if (nextValue < 0)
        {
            TempData["AdminError"] = "Stock cannot go below zero.";
            return RedirectToAction(nameof(Stock));
        }

        cake.StockQuantity = nextValue;
        await _db.SaveChangesAsync();

        TempData["AdminSuccess"] = "Stock adjusted successfully.";
        return RedirectToAction(nameof(Stock));
    }

    [HttpGet]
    public async Task<IActionResult> EditCake(int? id)
    {
        ViewBag.Flavors = await _db.Categories.Where(c => c.Group == "Flavor").OrderBy(c => c.Name).ToListAsync();
        ViewBag.Types = await _db.Categories.Where(c => c.Group == "Type").OrderBy(c => c.Name).ToListAsync();

        if (id is null)
        {
            return View(new Cake());
        }

        var cake = await _db.Cakes.FindAsync(id.Value);
        if (cake is null)
        {
            return NotFound();
        }

        return View(cake);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditCake(Cake cake)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Flavors = await _db.Categories.Where(c => c.Group == "Flavor").OrderBy(c => c.Name).ToListAsync();
            ViewBag.Types = await _db.Categories.Where(c => c.Group == "Type").OrderBy(c => c.Name).ToListAsync();
            return View(cake);
        }

        if (cake.Id == 0)
        {
            _db.Cakes.Add(cake);
        }
        else
        {
            _db.Cakes.Update(cake);
        }

        await _db.SaveChangesAsync();
        return RedirectToAction(nameof(Products));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCake(int id)
    {
        var cake = await _db.Cakes.FindAsync(id);
        if (cake is not null)
        {
            _db.Cakes.Remove(cake);
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Products));
    }

    public async Task<IActionResult> Categories(string search = "", int page = 1)
    {
        return View(await BuildTaxonomyViewModelAsync("Categories", "Type", search, page));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddCategory(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            _db.Categories.Add(new Category { Name = name.Trim(), Group = "Type" });
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Categories));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateCategory(int id, string name)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category is not null && category.Group == "Type" && !string.IsNullOrWhiteSpace(name))
        {
            category.Name = name.Trim();
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Categories));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteCategory(int id)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category is not null && category.Group == "Type")
        {
            _db.Categories.Remove(category);
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Categories));
    }

    public async Task<IActionResult> Types(string search = "", int page = 1)
    {
        return View(await BuildTaxonomyViewModelAsync("Types", "Flavor", search, page));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddType(string name)
    {
        if (!string.IsNullOrWhiteSpace(name))
        {
            _db.Categories.Add(new Category { Name = name.Trim(), Group = "Flavor" });
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Types));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateType(int id, string name)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category is not null && category.Group == "Flavor" && !string.IsNullOrWhiteSpace(name))
        {
            category.Name = name.Trim();
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Types));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteType(int id)
    {
        var category = await _db.Categories.FindAsync(id);
        if (category is not null && category.Group == "Flavor")
        {
            _db.Categories.Remove(category);
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Types));
    }

    public async Task<IActionResult> Offers(string search = "", int page = 1)
    {
        page = NormalizePage(page);

        var query = _db.Offers.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(o =>
                o.Title.Contains(search) ||
                o.CouponCode.Contains(search) ||
                o.Description.Contains(search));
        }

        var totalItems = await query.CountAsync();
        var totalPages = TotalPages(totalItems, PageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var offers = await query
            .OrderByDescending(o => o.IsActive)
            .ThenByDescending(o => o.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return View(new AdminOffersViewModel
        {
            Offers = offers,
            Search = search,
            Page = page,
            TotalPages = totalPages
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveOffer(AdminOfferSaveInput input)
    {
        var offerId = input.Id ?? 0;
        input.Title = (input.Title ?? string.Empty).Trim();
        input.Description = (input.Description ?? string.Empty).Trim();
        input.CouponCode = (input.CouponCode ?? string.Empty).Trim().ToUpperInvariant();
        input.ApplicableType = string.IsNullOrWhiteSpace(input.ApplicableType)
            ? "All Cakes"
            : input.ApplicableType.Trim();

        var startsParsed = DateTime.TryParseExact(
            input.StartsOn,
            "yyyy-MM-ddTHH:mm",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeLocal,
            out var startsOnLocal);

        var endsParsed = DateTime.TryParseExact(
            input.EndsOn,
            "yyyy-MM-ddTHH:mm",
            CultureInfo.InvariantCulture,
            DateTimeStyles.AssumeLocal,
            out var endsOnLocal);

        if (!startsParsed)
        {
            startsParsed = DateTime.TryParse(input.StartsOn, CultureInfo.CurrentCulture, DateTimeStyles.AssumeLocal, out startsOnLocal);
        }

        if (!endsParsed)
        {
            endsParsed = DateTime.TryParse(input.EndsOn, CultureInfo.CurrentCulture, DateTimeStyles.AssumeLocal, out endsOnLocal);
        }

        if (startsParsed)
        {
            startsOnLocal = DateTime.SpecifyKind(startsOnLocal, DateTimeKind.Local);
        }

        if (endsParsed)
        {
            endsOnLocal = DateTime.SpecifyKind(endsOnLocal, DateTimeKind.Local);
        }

        var startsOnUtc = startsOnLocal.ToUniversalTime();
        var endsOnUtc = endsOnLocal.ToUniversalTime();

        if (
            string.IsNullOrWhiteSpace(input.Title) ||
            string.IsNullOrWhiteSpace(input.Description) ||
            string.IsNullOrWhiteSpace(input.CouponCode) ||
            input.DiscountPercent <= 0 ||
            input.DiscountPercent > 100)
        {
            TempData["AdminError"] = "Please enter valid offer values.";
            return RedirectToAction(nameof(Offers));
        }

        if (!startsParsed || !endsParsed)
        {
            TempData["AdminError"] = "Please enter valid start and end date/time.";
            return RedirectToAction(nameof(Offers));
        }

        if (endsOnUtc <= startsOnUtc)
        {
            TempData["AdminError"] = "Offer end date must be after start date.";
            return RedirectToAction(nameof(Offers));
        }

        var duplicateCodeExists = await _db.Offers
            .AnyAsync(o => o.CouponCode == input.CouponCode && o.Id != offerId);

        if (duplicateCodeExists)
        {
            TempData["AdminError"] = "Coupon code already exists. Please use a different code.";
            return RedirectToAction(nameof(Offers));
        }

        if (offerId == 0)
        {
            var offer = new Offer
            {
                Title = input.Title,
                Description = input.Description,
                CouponCode = input.CouponCode,
                ApplicableType = input.ApplicableType,
                DiscountPercent = input.DiscountPercent,
                StartsOn = startsOnUtc,
                EndsOn = endsOnUtc,
                IsActive = input.IsActive
            };

            _db.Offers.Add(offer);
            TempData["AdminSuccess"] = "Offer added successfully.";
        }
        else
        {
            var existing = await _db.Offers.FindAsync(offerId);
            if (existing is null)
            {
                TempData["AdminError"] = "Offer not found.";
                return RedirectToAction(nameof(Offers));
            }

            existing.Title = input.Title;
            existing.Description = input.Description;
            existing.CouponCode = input.CouponCode;
            existing.ApplicableType = input.ApplicableType;
            existing.DiscountPercent = input.DiscountPercent;
            existing.StartsOn = startsOnUtc;
            existing.EndsOn = endsOnUtc;
            existing.IsActive = input.IsActive;
            TempData["AdminSuccess"] = "Offer updated successfully.";
        }

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            TempData["AdminError"] = "Unable to save the offer due to a database error.";
            return RedirectToAction(nameof(Offers));
        }

        return RedirectToAction(nameof(Offers));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteOffer(int id)
    {
        var offer = await _db.Offers.FindAsync(id);
        if (offer is not null)
        {
            _db.Offers.Remove(offer);
            await _db.SaveChangesAsync();
            TempData["AdminSuccess"] = "Offer deleted successfully.";
        }

        return RedirectToAction(nameof(Offers));
    }

    public async Task<IActionResult> Orders(string search = "", string status = "", int page = 1)
    {
        page = NormalizePage(page);

        var query = _db.Orders.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(o =>
                o.OrderNumber.Contains(search) ||
                o.UserId.Contains(search) ||
                o.ShippingAddress.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(o => o.Status == status);
        }

        var totalItems = await query.CountAsync();
        var totalPages = TotalPages(totalItems, PageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var orders = await query
            .OrderByDescending(o => o.OrderedOn)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return View(new AdminOrdersViewModel
        {
            Orders = orders,
            Search = search,
            Status = status,
            Page = page,
            TotalPages = totalPages
        });
    }

    public async Task<IActionResult> CustomMessages(string search = "", int page = 1)
    {
        page = NormalizePage(page);

        var query = _db.OrderItems
            .AsNoTracking()
            .Include(i => i.Order)
            .Include(i => i.Cake)
            .Where(i => !string.IsNullOrWhiteSpace(i.CustomMessage));

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(i =>
                i.CustomMessage.Contains(search) ||
                i.CakeName.Contains(search) ||
                (i.Order != null && i.Order.OrderNumber.Contains(search)));
        }

        var totalItems = await query.CountAsync();
        var totalPages = TotalPages(totalItems, PageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var messages = await query
            .OrderByDescending(i => i.Id)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return View(new AdminCustomizationMessagesViewModel
        {
            Messages = messages,
            Search = search,
            Page = page,
            TotalPages = totalPages
        });
    }

    public async Task<IActionResult> Reviews(string search = "", bool pendingOnly = false, int page = 1)
    {
        page = NormalizePage(page);

        var query = _db.Reviews
            .AsNoTracking()
            .Include(r => r.Cake)
            .Include(r => r.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(r =>
                r.Comment.Contains(search) ||
                (r.Cake != null && r.Cake.Name.Contains(search)) ||
                (r.User != null && (r.User.FullName.Contains(search) || (r.User.Email ?? string.Empty).Contains(search))));
        }

        if (pendingOnly)
        {
            query = query.Where(r => !r.IsApproved);
        }

        var totalItems = await query.CountAsync();
        var totalPages = TotalPages(totalItems, PageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var reviews = await query
            .OrderBy(r => r.IsApproved)
            .ThenByDescending(r => r.CreatedAt)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .Select(r => new AdminReviewRowViewModel
            {
                ReviewId = r.ReviewId,
                CakeId = r.CakeId,
                CakeName = r.Cake != null ? r.Cake.Name : "Cake",
                UserName = r.User != null ? r.User.FullName : "Customer",
                UserEmail = r.User != null ? (r.User.Email ?? string.Empty) : string.Empty,
                Rating = r.Rating,
                Comment = r.Comment,
                CreatedAt = r.CreatedAt,
                IsApproved = r.IsApproved
            })
            .ToListAsync();

        return View(new AdminReviewsViewModel
        {
            Reviews = reviews,
            Search = search,
            PendingOnly = pendingOnly,
            Page = page,
            TotalPages = totalPages,
            TotalItems = totalItems
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveReview(int reviewId)
    {
        var review = await _db.Reviews.FindAsync(reviewId);
        if (review is null)
        {
            TempData["AdminError"] = "Review not found.";
            return RedirectToAction(nameof(Reviews));
        }

        review.IsApproved = true;
        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = "Review approved and now visible in the shop.";

        return RedirectToAction(nameof(Reviews));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteReview(int reviewId)
    {
        var review = await _db.Reviews.FindAsync(reviewId);
        if (review is null)
        {
            TempData["AdminError"] = "Review not found.";
            return RedirectToAction(nameof(Reviews));
        }

        _db.Reviews.Remove(review);
        await _db.SaveChangesAsync();
        TempData["AdminSuccess"] = "Review deleted.";

        return RedirectToAction(nameof(Reviews));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateOrderStatus(int id, string status)
    {
        var order = await _db.Orders.FindAsync(id);
        if (order is not null && !string.IsNullOrWhiteSpace(status))
        {
            order.Status = status;
            await _db.SaveChangesAsync();
        }

        return RedirectToAction(nameof(Orders));
    }

    public async Task<IActionResult> Reports()
    {
        return View(await BuildReportsViewModelAsync());
    }

    public async Task<IActionResult> ExportSalesCsv()
    {
        var report = await BuildReportsViewModelAsync();

        var sb = new StringBuilder();
        sb.AppendLine("Metric,Value");
        sb.AppendLine($"Total Sales,{report.TotalSales.ToString(CultureInfo.InvariantCulture)}");
        sb.AppendLine($"Total Orders,{report.TotalOrders}");
        sb.AppendLine($"Average Order Value,{report.AverageOrderValue.ToString(CultureInfo.InvariantCulture)}");
        sb.AppendLine();
        sb.AppendLine("Month,Revenue");

        foreach (var item in report.MonthlySales)
        {
            sb.AppendLine($"{item.Label},{item.Total.ToString(CultureInfo.InvariantCulture)}");
        }

        sb.AppendLine();
        sb.AppendLine("Top Cake,Quantity");
        foreach (var cake in report.TopSellingCakes)
        {
            sb.AppendLine($"{cake.Name},{cake.Quantity}");
        }

        return File(
            Encoding.UTF8.GetBytes(sb.ToString()),
            "text/csv",
            $"sweetslice-report-{DateTime.UtcNow:yyyyMMdd}.csv");
    }

    public async Task<IActionResult> ExportSalesPdf()
    {
        var report = await BuildReportsViewModelAsync();

        var pdfBytes = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Margin(28);
                page.Size(PageSizes.A4);

                page.Header().Column(col =>
                {
                    col.Item().Text("SweetSlice Sales Report").Bold().FontSize(18);
                    col.Item().Text($"Generated on {DateTime.Now:dd MMM yyyy hh:mm tt}").FontSize(10);
                });

                page.Content().Column(col =>
                {
                    col.Spacing(10);
                    col.Item().Text($"Total Sales: Rs. {report.TotalSales}").SemiBold();
                    col.Item().Text($"Total Orders: {report.TotalOrders}").SemiBold();
                    col.Item().Text($"Average Order Value: Rs. {report.AverageOrderValue}").SemiBold();

                    col.Item().Text("Monthly Revenue").Bold().FontSize(14);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(def =>
                        {
                            def.RelativeColumn(1);
                            def.RelativeColumn(1);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Padding(4).Background("#F1D6DA").Text("Month").Bold();
                            header.Cell().Padding(4).Background("#F1D6DA").Text("Revenue").Bold();
                        });

                        foreach (var item in report.MonthlySales)
                        {
                            table.Cell().Padding(4).Text(item.Label);
                            table.Cell().Padding(4).Text($"Rs. {item.Total}");
                        }
                    });

                    col.Item().PaddingTop(8).Text("Top Selling Cakes").Bold().FontSize(14);
                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(def =>
                        {
                            def.RelativeColumn(2);
                            def.RelativeColumn(1);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Padding(4).Background("#F1D6DA").Text("Cake").Bold();
                            header.Cell().Padding(4).Background("#F1D6DA").Text("Quantity").Bold();
                        });

                        foreach (var item in report.TopSellingCakes)
                        {
                            table.Cell().Padding(4).Text(item.Name);
                            table.Cell().Padding(4).Text(item.Quantity.ToString(CultureInfo.InvariantCulture));
                        }
                    });
                });
            });
        }).GeneratePdf();

        return File(pdfBytes, "application/pdf", $"sweetslice-report-{DateTime.UtcNow:yyyyMMdd}.pdf");
    }

    public async Task<IActionResult> Settings()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            TempData["AdminError"] = "Unable to load profile settings.";
            return RedirectToAction(nameof(Index));
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            TempData["AdminError"] = "Admin account not found.";
            return RedirectToAction(nameof(Index));
        }

        return View(new AdminSettingsViewModel
        {
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            Address = user.Address,
            ProfileImageUrl = user.ProfileImageUrl
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(AdminSettingsViewModel vm)
    {
        if (!ModelState.IsValid)
        {
            TempData["AdminError"] = "Please correct the highlighted fields.";
            return View(vm);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            TempData["AdminError"] = "Unable to save profile settings.";
            return View(vm);
        }

        var user = await _userManager.FindByIdAsync(userId);
        if (user is null)
        {
            TempData["AdminError"] = "Admin account not found.";
            return View(vm);
        }

        user.FullName = vm.FullName.Trim();
        user.Email = vm.Email.Trim();
        user.UserName = vm.Email.Trim();
        user.PhoneNumber = vm.PhoneNumber?.Trim() ?? string.Empty;
        user.Address = vm.Address?.Trim() ?? string.Empty;
        user.ProfileImageUrl = string.IsNullOrWhiteSpace(vm.ProfileImageUrl)
            ? user.ProfileImageUrl
            : vm.ProfileImageUrl.Trim();

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            TempData["AdminError"] = string.Join(" ", updateResult.Errors.Select(e => e.Description));
            return View(vm);
        }

        if (!string.IsNullOrWhiteSpace(vm.NewPassword))
        {
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var resetResult = await _userManager.ResetPasswordAsync(user, token, vm.NewPassword);

            if (!resetResult.Succeeded)
            {
                TempData["AdminError"] = string.Join(" ", resetResult.Errors.Select(e => e.Description));
                return View(vm);
            }
        }

        TempData["AdminSuccess"] = "Admin profile settings saved successfully.";
        return RedirectToAction(nameof(Settings));
    }

    private async Task<AdminTaxonomyViewModel> BuildTaxonomyViewModelAsync(string heading, string group, string search, int page)
    {
        page = NormalizePage(page);

        var query = _db.Categories
            .AsNoTracking()
            .Where(c => c.Group == group);

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(c => c.Name.Contains(search));
        }

        var totalItems = await query.CountAsync();
        var totalPages = TotalPages(totalItems, PageSize);
        if (page > totalPages)
        {
            page = totalPages;
        }

        var items = await query
            .OrderBy(c => c.Name)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync();

        return new AdminTaxonomyViewModel
        {
            Heading = heading,
            Group = group,
            Search = search,
            Items = items,
            Page = page,
            TotalPages = totalPages
        };
    }

    private async Task<AdminReportsViewModel> BuildReportsViewModelAsync()
    {
        var orders = await _db.Orders.AsNoTracking().ToListAsync();
        var orderItems = await _db.OrderItems.AsNoTracking().ToListAsync();

        var monthly = orders
            .GroupBy(o => new { o.OrderedOn.Year, o.OrderedOn.Month })
            .Select(g => new SalesPointViewModel
            {
                Label = $"{g.Key.Year}-{g.Key.Month:00}",
                Total = g.Sum(x => x.Total)
            })
            .OrderBy(x => x.Label)
            .ToList();

        var topCakes = orderItems
            .GroupBy(i => i.CakeName)
            .Select(g => new TopCakeViewModel
            {
                Name = g.Key,
                Quantity = g.Sum(x => x.Quantity)
            })
            .OrderByDescending(x => x.Quantity)
            .Take(10)
            .ToList();

        var totalSales = orders.Sum(o => o.Total);
        var totalOrders = orders.Count;

        return new AdminReportsViewModel
        {
            TotalSales = totalSales,
            TotalOrders = totalOrders,
            AverageOrderValue = totalOrders > 0 ? totalSales / totalOrders : 0,
            MonthlySales = monthly,
            TopSellingCakes = topCakes
        };
    }

    private static int NormalizePage(int page)
    {
        return page < 1 ? 1 : page;
    }

    private static int TotalPages(int totalItems, int pageSize)
    {
        if (totalItems <= 0)
        {
            return 1;
        }

        return (int)Math.Ceiling(totalItems / (double)pageSize);
    }
}
