using System.ComponentModel.DataAnnotations.Schema;

namespace SweetSliceCake.Models;

public class Cake
{
    public int Id { get; set; }
    public int StockQuantity { get; set; }
    public int LowStockThreshold { get; set; } = 5;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public int FlavorCategoryId { get; set; }
    public int TypeCategoryId { get; set; }
    public bool IsOffer { get; set; }
    public bool IsNewArrival { get; set; }
    public int PopularityScore { get; set; }

    [NotMapped]
    public int CakeId
    {
        get => Id;
        set => Id = value;
    }

    [NotMapped]
    public bool IsInStock => StockQuantity > 0;

    [NotMapped]
    public string Flavour => FlavorCategory?.Name ?? string.Empty;

    [NotMapped]
    public string Type => TypeCategory?.Name ?? string.Empty;

    public Category? FlavorCategory { get; set; }
    public Category? TypeCategory { get; set; }
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}
