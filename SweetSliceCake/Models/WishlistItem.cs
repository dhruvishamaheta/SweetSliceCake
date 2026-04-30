namespace SweetSliceCake.Models;

public class WishlistItem
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int CakeId { get; set; }

    public ApplicationUser? User { get; set; }
    public Cake? Cake { get; set; }
}
