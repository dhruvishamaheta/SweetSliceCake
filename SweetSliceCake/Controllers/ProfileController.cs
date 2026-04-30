using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SweetSliceCake.Data;
using SweetSliceCake.Models;
using SweetSliceCake.ViewModels;

namespace SweetSliceCake.Controllers;

[Authorize]
public class ProfileController : Controller
{
    private readonly ApplicationDbContext _db;

    public ProfileController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var user = await _db.Users.FirstAsync(u => u.Id == userId);
        var orders = await _db.Orders
            .Where(o => o.UserId == userId)
            .Include(o => o.Items)
            .OrderByDescending(o => o.OrderedOn)
            .ToListAsync();

        var wishlist = await _db.WishlistItems
            .Where(w => w.UserId == userId)
            .Include(w => w.Cake)
            .OrderByDescending(w => w.Id)
            .Take(6)
            .ToListAsync();

        var savedAddresses = DeserializeSavedAddresses(user.SavedAddressesJson);

        var vm = new ProfileViewModel
        {
            FullName = user.FullName,
            PhoneNumber = user.PhoneNumber ?? string.Empty,
            EmailAddress = user.Email ?? string.Empty,
            Address = user.Address,
            DateOfBirth = user.DateOfBirth,
            SavedAddressesText = string.Join(Environment.NewLine, savedAddresses),
            NotificationPreferences = user.NotificationPreferences,
            ProfileImageUrl = user.ProfileImageUrl,
            Orders = orders,
            WishlistItems = wishlist,
            ReviewableItems = await BuildReviewableItemsAsync(userId)
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(ProfileViewModel vm, IFormFile? profileImage)
    {
        if (!ModelState.IsValid)
        {
            var userIdForInvalidState = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
            vm.Orders = await _db.Orders
                .Where(o => o.UserId == userIdForInvalidState)
                .OrderByDescending(o => o.OrderedOn)
                .ToListAsync();

            vm.WishlistItems = await _db.WishlistItems
                .Where(w => w.UserId == userIdForInvalidState)
                .Include(w => w.Cake)
                .OrderByDescending(w => w.Id)
                .Take(6)
                .ToListAsync();

            vm.ReviewableItems = await BuildReviewableItemsAsync(userIdForInvalidState);

            return View("Index", vm);
        }

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var user = await _db.Users.FirstAsync(u => u.Id == userId);
        user.FullName = vm.FullName;
        user.PhoneNumber = vm.PhoneNumber;
        user.Address = vm.Address;
        user.DateOfBirth = vm.DateOfBirth;
        user.NotificationPreferences = string.IsNullOrWhiteSpace(vm.NotificationPreferences)
            ? "All"
            : vm.NotificationPreferences;

        if (Request.HasFormContentType && Request.Form.ContainsKey(nameof(ProfileViewModel.SavedAddressesText)))
        {
            user.SavedAddressesJson = JsonSerializer.Serialize(ParseSavedAddresses(vm.SavedAddressesText));
        }

        if (!string.IsNullOrWhiteSpace(vm.ProfileImageUrl))
        {
            user.ProfileImageUrl = vm.ProfileImageUrl;
        }

        if (profileImage is not null && profileImage.Length > 0)
        {
            var uploadsPath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "profiles");
            Directory.CreateDirectory(uploadsPath);
            var fileName = $"{Guid.NewGuid()}-{Path.GetFileName(profileImage.FileName)}";
            var fullPath = Path.Combine(uploadsPath, fileName);

            await using var stream = new FileStream(fullPath, FileMode.Create);
            await profileImage.CopyToAsync(stream);

            user.ProfileImageUrl = $"/uploads/profiles/{fileName}";
        }

        await _db.SaveChangesAsync();
        TempData["ProfileMessage"] = "Profile updated successfully.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitReview(ReviewSubmissionInput input)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        if (input.Rating < 1 || input.Rating > 5)
        {
            TempData["ProfileMessage"] = "Please select a valid star rating from 1 to 5.";
            return RedirectToAction(nameof(Index));
        }

        if (string.IsNullOrWhiteSpace(input.Comment))
        {
            TempData["ProfileMessage"] = "Please add a short review comment.";
            return RedirectToAction(nameof(Index));
        }

        if (input.Comment.Length > 500)
        {
            TempData["ProfileMessage"] = "Review comment cannot exceed 500 characters.";
            return RedirectToAction(nameof(Index));
        }

        var purchasedDeliveredItem = await _db.OrderItems
            .AsNoTracking()
            .Include(i => i.Order)
            .FirstOrDefaultAsync(i =>
                i.OrderId == input.OrderId &&
                i.CakeId == input.CakeId &&
                i.Order != null &&
                i.Order.UserId == userId &&
                i.Order.Status == "Delivered");

        if (purchasedDeliveredItem is null)
        {
            TempData["ProfileMessage"] = "You can review only delivered cakes from your order history.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            _db.Reviews.Add(new Review
            {
                CakeId = input.CakeId,
                UserId = userId,
                Rating = input.Rating,
                Comment = input.Comment.Trim(),
                CreatedAt = DateTime.UtcNow,
                IsApproved = false
            });

            await _db.SaveChangesAsync();
            TempData["ProfileMessage"] = "Thanks for sharing your review. It is now pending admin approval.";
        }
        catch
        {
            TempData["ProfileMessage"] = "We could not save your review right now. Please try again.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reorder(int orderId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

        if (order is null || order.Items.Count == 0)
        {
            TempData["ProfileMessage"] = "Order not found or no items available for reorder.";
            return RedirectToAction(nameof(Index));
        }

        foreach (var item in order.Items)
        {
            var cartItem = await _db.CartItems.FirstOrDefaultAsync(c => c.UserId == userId && c.CakeId == item.CakeId);
            if (cartItem is null)
            {
                _db.CartItems.Add(new CartItem
                {
                    UserId = userId,
                    CakeId = item.CakeId,
                    Quantity = Math.Max(1, item.Quantity)
                });
            }
            else
            {
                cartItem.Quantity += Math.Max(1, item.Quantity);
            }
        }

        await _db.SaveChangesAsync();
        TempData["ProfileMessage"] = "Items added to cart from this order.";
        return RedirectToAction("Index", "Cart");
    }

    [HttpGet]
    public async Task<IActionResult> DownloadInvoice(int orderId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.Id == orderId && o.UserId == userId);

        if (order is null)
        {
            return NotFound();
        }

        var pdf = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(24);
                page.PageColor("#F4F1EC");
                page.DefaultTextStyle(x => x.FontSize(10.5f).FontColor("#2F2A26"));

                page.Content().Padding(8).Border(1).BorderColor("#B9B1A7").Column(col =>
                {
                    col.Spacing(10);

                    col.Item().Padding(12).Border(1).BorderColor("#B9B1A7").Row(row =>
                    {
                        row.AutoItem().Text("🍰").FontSize(24);
                        row.ConstantItem(8);
                        row.RelativeItem().Text("SweetSlice - Order Invoice").FontSize(25).SemiBold().FontColor("#4F3528");
                    });

                    col.Item().PaddingHorizontal(8).Row(row =>
                    {
                        row.RelativeItem().Element(x => InfoTile(x, "Invoice Date", DateTime.UtcNow.ToString("dd MMM yyyy")));
                        row.RelativeItem().Element(x => InfoTile(x, "Order #", order.OrderNumber));
                        row.RelativeItem().Element(x => InfoTile(x, "Ordered On", order.OrderedOn.ToLocalTime().ToString("dd MMM yyyy")));
                        row.RelativeItem().Element(x => InfoTile(x, "Status", order.Status));
                    });

                    col.Item().PaddingHorizontal(8).Border(1).BorderColor("#CDC5BB").Padding(10).Column(info =>
                    {
                        info.Spacing(4);
                        info.Item().Text("Customer Details").SemiBold().FontColor("#5B3B2D");
                        info.Item().Text($"Name: {user?.FullName ?? "Customer"}");
                        info.Item().Text($"Email: {user?.Email ?? "N/A"}");
                        info.Item().Text($"Mobile No: {(!string.IsNullOrWhiteSpace(user?.PhoneNumber) ? user.PhoneNumber : "N/A")}");
                        info.Item().Text($"Shipping Address: {order.ShippingAddress}");
                    });

                    col.Item().PaddingTop(4).PaddingHorizontal(8).Table(table =>
                    {
                        table.ColumnsDefinition(columns =>
                        {
                            columns.RelativeColumn(5);
                            columns.RelativeColumn(1.4f);
                            columns.RelativeColumn(2f);
                            columns.RelativeColumn(2f);
                        });

                        table.Header(header =>
                        {
                            header.Cell().Element(c => HeaderCell(c, "Item"));
                            header.Cell().Element(c => HeaderCell(c, "Qty", true));
                            header.Cell().Element(c => HeaderCell(c, "Unit", true));
                            header.Cell().Element(c => HeaderCell(c, "Total", true));
                        });

                        foreach (var item in order.Items)
                        {
                            table.Cell().Element(cell =>
                            {
                                cell.BorderBottom(1).BorderColor("#E0DAD1").PaddingVertical(8).Column(c =>
                                {
                                    c.Spacing(2);
                                    c.Item().Text(item.CakeName).SemiBold();
                                    c.Item().Text(string.IsNullOrWhiteSpace(item.CustomMessage)
                                        ? "Custom text: -"
                                        : $"Custom text: {item.CustomMessage}")
                                        .FontSize(9)
                                        .FontColor("#6A5E53");
                                });
                            });

                            table.Cell().Element(cell => DataCell(cell, item.Quantity.ToString(), true));
                            table.Cell().Element(cell => DataCell(cell, $"Rs. {item.UnitPrice:0.00}", true));
                            table.Cell().Element(cell => DataCell(cell, $"Rs. {(item.UnitPrice * item.Quantity):0.00}", true));
                        }
                    });

                    col.Item().PaddingTop(4).PaddingHorizontal(8).AlignRight().Width(215).Border(1).BorderColor("#CCC4B9").Padding(10).Column(summary =>
                    {
                        summary.Spacing(5);
                        summary.Item().Row(r => { r.RelativeItem().Text("Subtotal"); r.AutoItem().Text($"Rs. {order.Subtotal:0.00}"); });
                        summary.Item().Row(r => { r.RelativeItem().Text("Tax"); r.AutoItem().Text($"Rs. {order.Tax:0.00}"); });
                        summary.Item().Row(r => { r.RelativeItem().Text("Discount"); r.AutoItem().Text($"Rs. {order.DiscountAmount:0.00}"); });
                        summary.Item().LineHorizontal(1).LineColor("#D2CAC0");
                        summary.Item().Row(r =>
                        {
                            r.RelativeItem().Text("Grand Total").SemiBold().FontSize(14).FontColor("#33251E");
                            r.AutoItem().Text($"Rs. {order.Total:0.00}").SemiBold().FontSize(14).FontColor("#33251E");
                        });
                    });

                    col.Item().PaddingTop(14).AlignCenter().Text("Thank you for choosing SweetSlice!").FontColor("#5C524B");
                });

                static void InfoTile(IContainer container, string label, string value)
                {
                    container.Border(1).BorderColor("#CDC5BB").Padding(8).Column(c =>
                    {
                        c.Item().Text(label).FontSize(8.5f).FontColor("#6C6158");
                        c.Item().Text(value).SemiBold().FontSize(10.5f).FontColor("#302B27");
                    });
                }

                static void HeaderCell(IContainer container, string text, bool right = false)
                {
                    var header = container.Background("#8E4A63").PaddingVertical(7).PaddingHorizontal(8);
                    if (right)
                    {
                        header.AlignRight().Text(text).SemiBold().FontColor("#FFFFFF");
                    }
                    else
                    {
                        header.Text(text).SemiBold().FontColor("#FFFFFF");
                    }
                }

                static void DataCell(IContainer container, string text, bool right = false)
                {
                    var cell = container.BorderBottom(1).BorderColor("#E0DAD1").PaddingVertical(10).PaddingHorizontal(8);
                    if (right)
                    {
                        cell.AlignRight().Text(text);
                    }
                    else
                    {
                        cell.Text(text);
                    }
                }
            });
        }).GeneratePdf();

        return File(pdf, "application/pdf", $"invoice-{order.OrderNumber}.pdf");
    }

    private static List<string> DeserializeSavedAddresses(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new List<string>();
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    private static List<string> ParseSavedAddresses(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return new List<string>();
        }

        return text
            .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Trim())
            .Where(x => x.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private async Task<List<ReviewableOrderItemViewModel>> BuildReviewableItemsAsync(string userId)
    {
        var deliveredItems = await _db.OrderItems
            .AsNoTracking()
            .Include(i => i.Order)
            .Include(i => i.Cake)
            .Where(i => i.Order != null && i.Order.UserId == userId && i.Order.Status == "Delivered")
            .OrderByDescending(i => i.Order!.OrderedOn)
            .ToListAsync();

        var cakeIds = deliveredItems.Select(i => i.CakeId).Distinct().ToList();
        var latestReviewsByCakeId = cakeIds.Count == 0
            ? new Dictionary<int, ReviewDisplayItemViewModel>()
            : await _db.Reviews
                .AsNoTracking()
                .Where(r => r.UserId == userId && cakeIds.Contains(r.CakeId))
                .GroupBy(r => r.CakeId)
                .Select(g => new
                {
                    CakeId = g.Key,
                    Latest = g
                        .OrderByDescending(x => x.CreatedAt)
                        .Select(x => new ReviewDisplayItemViewModel
                        {
                            ReviewId = x.ReviewId,
                            Rating = x.Rating,
                            Comment = x.Comment,
                            CreatedAt = x.CreatedAt,
                            UserName = "You"
                        })
                        .First()
                })
                .ToDictionaryAsync(x => x.CakeId, x => x.Latest);

        var result = new List<ReviewableOrderItemViewModel>();
        foreach (var item in deliveredItems)
        {
            latestReviewsByCakeId.TryGetValue(item.CakeId, out var latestReview);

            result.Add(new ReviewableOrderItemViewModel
            {
                OrderId = item.OrderId,
                OrderNumber = item.Order?.OrderNumber ?? string.Empty,
                OrderedOn = item.Order?.OrderedOn ?? DateTime.UtcNow,
                CakeId = item.CakeId,
                CakeName = item.CakeName,
                CakeImageUrl = item.Cake?.ImageUrl ?? string.Empty,
                UnitPrice = item.UnitPrice,
                Quantity = item.Quantity,
                LatestReview = latestReview
            });
        }

        return result;
    }
}
