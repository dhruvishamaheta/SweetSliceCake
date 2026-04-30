using SweetSliceCake.Models;

namespace SweetSliceCake.ViewModels;

public class CakeDetailViewModel
{
    public Cake Cake { get; set; } = default!;
    public double AverageRating { get; set; }
    public int ReviewCount { get; set; }
    public List<CakeDetailGalleryItemViewModel> GalleryItems { get; set; } = new();
    public List<CakeDetailIngredientTabViewModel> IngredientTabs { get; set; } = new();
    public List<CakeDetailOptionGroupViewModel> CustomizationGroups { get; set; } = new();
    public List<CakeDetailNutritionItemViewModel> NutritionItems { get; set; } = new();
    public List<CakeDetailReviewCardViewModel> ReviewCards { get; set; } = new();
    public List<CakeDetailRecommendationViewModel> RelatedCakes { get; set; } = new();
    public List<CakeDetailRecommendationViewModel> AiSuggestions { get; set; } = new();
    public List<CakeDetailFlavorMetricViewModel> FlavorProfile { get; set; } = new();

    public string OccasionBadge { get; set; } = string.Empty;
    public string Tagline { get; set; } = string.Empty;
    public string Story { get; set; } = string.Empty;
    public string ChefNote { get; set; } = string.Empty;
    public string PersonalizationPlaceholder { get; set; } = string.Empty;
    public string StockNotice { get; set; } = string.Empty;

    public DateTime OfferEndsAtUtc { get; set; }
    public int LiveViewers { get; set; }
    public int LiveOrders { get; set; }
    public int SweetPoints { get; set; }
    public int StockLeft { get; set; }
    public bool IsOfferActive { get; set; }
}

public class CakeDetailGalleryItemViewModel
{
    public string ImageUrl { get; set; } = string.Empty;
    public string Caption { get; set; } = string.Empty;
}

public class CakeDetailIngredientTabViewModel
{
    public string Key { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public List<string> Items { get; set; } = new();
}

public class CakeDetailOptionGroupViewModel
{
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public List<string> Options { get; set; } = new();
}

public class CakeDetailNutritionItemViewModel
{
    public string Label { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    public string Hint { get; set; } = string.Empty;
}

public class CakeDetailReviewCardViewModel
{
    public string UserName { get; set; } = string.Empty;
    public string Comment { get; set; } = string.Empty;
    public int Rating { get; set; }
    public DateTime CreatedAt { get; set; }
    public string PhotoUrl { get; set; } = string.Empty;
}

public class CakeDetailRecommendationViewModel
{
    public int CakeId { get; set; }
    public string Name { get; set; } = string.Empty;
    public string ImageUrl { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public decimal Price { get; set; }
}

public class CakeDetailFlavorMetricViewModel
{
    public string Label { get; set; } = string.Empty;
    public int Value { get; set; }
}