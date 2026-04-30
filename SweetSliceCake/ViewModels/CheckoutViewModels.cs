using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using SweetSliceCake.Models;

namespace SweetSliceCake.ViewModels;

public class CheckoutAddressViewModel
{
    public string CustomerFullName { get; set; } = string.Empty;
    public string CustomerPhoneNumber { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    [Required]
    public string PaymentMethod { get; set; } = "Cash on Delivery";

    public string CardNumber { get; set; } = string.Empty;
    public string CardExpiry { get; set; } = string.Empty;
    public string CardCvv { get; set; } = string.Empty;
    public string UpiId { get; set; } = string.Empty;

    public string CouponCode { get; set; } = string.Empty;
    public List<SelectListItem> AvailableCoupons { get; set; } = new();

    public List<CartItem> Items { get; set; } = new();
    public decimal Subtotal { get; set; }
    public decimal Tax { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public decimal OriginalTotal => Subtotal + Tax;
    public string CouponMessage { get; set; } = string.Empty;
    public bool CouponApplied { get; set; }
}

public class CheckoutPaymentViewModel
{
    [Required]
    public string PaymentMethod { get; set; } = "Cash on Delivery";

    public string CouponCode { get; set; } = string.Empty;
}

public class CheckoutConfirmViewModel
{
    public List<CartItem> Items { get; set; } = new();
    public string Address { get; set; } = string.Empty;
    public string PaymentMethod { get; set; } = string.Empty;
    public string CouponCode { get; set; } = string.Empty;
    public decimal Subtotal { get; set; }
    public decimal Tax { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
}

public class CheckoutCompleteViewModel
{
    public string OrderNumber { get; set; } = string.Empty;
    public DateTime OrderedOn { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public string ShippingAddress { get; set; } = string.Empty;
    public List<OrderItem> Items { get; set; } = new();
    public decimal Subtotal { get; set; }
    public decimal Tax { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
}
