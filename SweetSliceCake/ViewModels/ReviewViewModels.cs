using System.ComponentModel.DataAnnotations;

namespace SweetSliceCake.ViewModels;

public class CakeReviewSummaryViewModel
{
    public int CakeId { get; set; }
    public double AverageRating { get; set; }
    public int TotalReviews { get; set; }
    public List<ReviewDisplayItemViewModel> RecentReviews { get; set; } = new();
}

public class ReviewDisplayItemViewModel
{
    public int ReviewId { get; set; }
    public int Rating { get; set; }
    public string Comment { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public string UserName { get; set; } = "Customer";
}

public class ReviewSubmissionInput
{
    [Required]
    public int CakeId { get; set; }

    [Required]
    public int OrderId { get; set; }

    [Range(1, 5)]
    public int Rating { get; set; }

    [Required]
    [StringLength(500)]
    public string Comment { get; set; } = string.Empty;
}

public class ReviewableOrderItemViewModel
{
    public int OrderId { get; set; }
    public string OrderNumber { get; set; } = string.Empty;
    public DateTime OrderedOn { get; set; }
    public int CakeId { get; set; }
    public string CakeName { get; set; } = string.Empty;
    public string CakeImageUrl { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public ReviewDisplayItemViewModel? LatestReview { get; set; }
}

public class AdminReviewRowViewModel
{
    public int ReviewId { get; set; }
    public int CakeId { get; set; }
    public string CakeName { get; set; } = string.Empty;
    public string UserName { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public int Rating { get; set; }
    public string Comment { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public bool IsApproved { get; set; }
}
