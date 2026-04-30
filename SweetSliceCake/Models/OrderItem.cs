namespace SweetSliceCake.Models;

public class OrderItem
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public int CakeId { get; set; }
    public string CakeName { get; set; } = string.Empty;
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public string CustomMessage { get; set; } = string.Empty;

    public Order? Order { get; set; }
    public Cake? Cake { get; set; }
}
