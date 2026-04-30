using System.ComponentModel.DataAnnotations;

namespace SweetSliceCake.Models;

public class Review
{
    public int ReviewId { get; set; }
    public int CakeId { get; set; }
    public string UserId { get; set; } = string.Empty;

    [Range(1, 5)]
    public int Rating { get; set; }

    [StringLength(500)]
    public string Comment { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsApproved { get; set; }

    public Cake? Cake { get; set; }
    public ApplicationUser? User { get; set; }
}
