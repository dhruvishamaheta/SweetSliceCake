namespace SweetSliceCake.Models;

public class CartItem
{
    public int Id { get; set; }
    public string UserId { get; set; } = string.Empty;
    public int CakeId { get; set; }
    public int Quantity { get; set; }
    public string CustomMessage { get; set; } = string.Empty;

    public ApplicationUser? User { get; set; }
    public Cake? Cake { get; set; }
}
