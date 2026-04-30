using SweetSliceCake.Models;
using System.ComponentModel.DataAnnotations;

namespace SweetSliceCake.ViewModels;

public class AdminDashboardViewModel
{
    public int TotalOrders { get; set; }
    public decimal TotalRevenue { get; set; }
    public int TotalUsers { get; set; }
    public int TotalProducts { get; set; }
    public int ActiveOffers { get; set; }
    public int PendingQueries { get; set; }
    public int PendingOrders { get; set; }
    public int PendingReviews { get; set; }
    public int LowStockItems { get; set; }
    public int ActiveUsers { get; set; }
    public List<Order> RecentOrders { get; set; } = new();
    public List<string> SalesLabels { get; set; } = new();
    public List<decimal> SalesValues { get; set; } = new();
    public List<string> TopCakeLabels { get; set; } = new();
    public List<int> TopCakeQuantities { get; set; } = new();
    public List<string> CategoryLabels { get; set; } = new();
    public List<int> CategoryProductCounts { get; set; } = new();
    public List<LowStockAlertItemViewModel> LowStockAlerts { get; set; } = new();
}

public class LowStockAlertItemViewModel
{
    public int CakeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public int StockQuantity { get; set; }
    public int LowStockThreshold { get; set; }
}

public class AdminUsersViewModel
{
    public List<AdminUserRowViewModel> Users { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public string RoleFilter { get; set; } = string.Empty;
    public int Page { get; set; }
    public int TotalPages { get; set; }
    public int TotalUsers { get; set; }
}

public class AdminUserRowViewModel
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Role { get; set; } = "Customer";
}

public class AdminQueriesViewModel
{
    public List<ContactMessage> Queries { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public bool PendingOnly { get; set; }
    public int Page { get; set; }
    public int TotalPages { get; set; }
    public int TotalItems { get; set; }
}

public class AdminProductsViewModel
{
    public List<Cake> Products { get; set; } = new();
    public List<Category> Categories { get; set; } = new();
    public List<Category> Types { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public int? CategoryId { get; set; }
    public int? TypeId { get; set; }
    public int Page { get; set; }
    public int TotalPages { get; set; }
    public int TotalItems { get; set; }
}

public class AdminTaxonomyViewModel
{
    public string Heading { get; set; } = string.Empty;
    public string Group { get; set; } = string.Empty;
    public List<Category> Items { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public int Page { get; set; }
    public int TotalPages { get; set; }
}

public class AdminOffersViewModel
{
    public List<Offer> Offers { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public int Page { get; set; }
    public int TotalPages { get; set; }
}

public class AdminOrdersViewModel
{
    public List<Order> Orders { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int Page { get; set; }
    public int TotalPages { get; set; }
}

public class AdminCustomizationMessagesViewModel
{
    public List<OrderItem> Messages { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public int Page { get; set; }
    public int TotalPages { get; set; }
}

public class AdminReviewsViewModel
{
    public List<AdminReviewRowViewModel> Reviews { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public bool PendingOnly { get; set; }
    public int Page { get; set; }
    public int TotalPages { get; set; }
    public int TotalItems { get; set; }
}

public class AdminStockRowViewModel
{
    public int CakeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Flavour { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public int StockQuantity { get; set; }
    public int LowStockThreshold { get; set; }
    public bool IsInStock { get; set; }
}

public class AdminStockViewModel
{
    public List<AdminStockRowViewModel> Items { get; set; } = new();
    public string Search { get; set; } = string.Empty;
    public bool LowOnly { get; set; }
    public int Page { get; set; }
    public int TotalPages { get; set; }
    public int TotalItems { get; set; }
}

public class AdminReportsViewModel
{
    public decimal TotalSales { get; set; }
    public int TotalOrders { get; set; }
    public decimal AverageOrderValue { get; set; }
    public List<SalesPointViewModel> MonthlySales { get; set; } = new();
    public List<TopCakeViewModel> TopSellingCakes { get; set; } = new();
}

public class SalesPointViewModel
{
    public string Label { get; set; } = string.Empty;
    public decimal Total { get; set; }
}

public class TopCakeViewModel
{
    public string Name { get; set; } = string.Empty;
    public int Quantity { get; set; }
}

public class AdminUserSaveInput
{
    public string? Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Role { get; set; } = "Customer";
    public string Password { get; set; } = string.Empty;
}

public class AdminOfferSaveInput
{
    public int? Id { get; set; }

    [Required]
    [MaxLength(120)]
    public string Title { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    public string Description { get; set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string CouponCode { get; set; } = string.Empty;

    [Required]
    [MaxLength(120)]
    public string ApplicableType { get; set; } = "All Cakes";

    [Range(0.01, 100)]
    public decimal DiscountPercent { get; set; }

    [Required]
    public string StartsOn { get; set; } = string.Empty;

    [Required]
    public string EndsOn { get; set; } = string.Empty;

    public bool IsActive { get; set; }
}

public class AdminSettingsViewModel
{
    [Required]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    public string PhoneNumber { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ProfileImageUrl { get; set; } = string.Empty;

    [MinLength(6)]
    public string NewPassword { get; set; } = string.Empty;

    [Compare(nameof(NewPassword))]
    public string ConfirmNewPassword { get; set; } = string.Empty;
}
