using SweetSliceCake.Models;

namespace SweetSliceCake.ViewModels;

public class ShopIndexViewModel
{
    public IEnumerable<Cake> Cakes { get; set; } = Enumerable.Empty<Cake>();
    public IEnumerable<Category> Flavors { get; set; } = Enumerable.Empty<Category>();
    public IEnumerable<Category> Types { get; set; } = Enumerable.Empty<Category>();
    public HashSet<int> WishlistedCakeIds { get; set; } = new();
    public HashSet<int> DiscountedCakeIds { get; set; } = new();
    public Dictionary<int, CakeReviewSummaryViewModel> ReviewSummaries { get; set; } = new();

    public string Search { get; set; } = string.Empty;
    public string Sort { get; set; } = "popularity";
    public string Flavor { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string AppliedCouponCode { get; set; } = string.Empty;
    public string AppliedCouponScope { get; set; } = string.Empty;
    public decimal AppliedCouponPercent { get; set; }

    public int Page { get; set; }
    public int TotalPages { get; set; }
}
