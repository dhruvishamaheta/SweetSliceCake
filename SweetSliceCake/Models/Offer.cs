namespace SweetSliceCake.Models;

public class Offer
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string CouponCode { get; set; } = string.Empty;
    public string ApplicableType { get; set; } = "All Cakes";
    public decimal DiscountPercent { get; set; }
    public DateTime StartsOn { get; set; }
    public DateTime EndsOn { get; set; }
    public bool IsActive { get; set; }
}
