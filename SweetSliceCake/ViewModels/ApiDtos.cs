using System.Text.Json.Serialization;

namespace SweetSliceCake.ViewModels;

public sealed class LoginRequest
{
    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    [JsonPropertyName("rememberMe")]
    public bool RememberMe { get; set; }
}

public sealed class RegisterRequest
{
    [JsonPropertyName("fullName")]
    public string FullName { get; set; } = string.Empty;

    [JsonPropertyName("email")]
    public string Email { get; set; } = string.Empty;

    [JsonPropertyName("password")]
    public string Password { get; set; } = string.Empty;

    [JsonPropertyName("phoneNumber")]
    public string PhoneNumber { get; set; } = string.Empty;

    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;
}

public sealed class CartItemUpsertRequest
{
    [JsonPropertyName("cakeId")]
    public int CakeId { get; set; }

    [JsonPropertyName("quantity")]
    public int Quantity { get; set; } = 1;

    [JsonPropertyName("customMessage")]
    public string CustomMessage { get; set; } = string.Empty;
}

public sealed class WishlistUpsertRequest
{
    [JsonPropertyName("cakeId")]
    public int CakeId { get; set; }
}

public sealed class CheckoutRequest
{
    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;

    [JsonPropertyName("paymentMethod")]
    public string PaymentMethod { get; set; } = "Cash on Delivery";

    [JsonPropertyName("couponCode")]
    public string CouponCode { get; set; } = string.Empty;
}

public sealed class ProfileUpdateRequest
{
    [JsonPropertyName("fullName")]
    public string FullName { get; set; } = string.Empty;

    [JsonPropertyName("phoneNumber")]
    public string PhoneNumber { get; set; } = string.Empty;

    [JsonPropertyName("address")]
    public string Address { get; set; } = string.Empty;

    [JsonPropertyName("dateOfBirth")]
    public DateTime? DateOfBirth { get; set; }

    [JsonPropertyName("notificationPreferences")]
    public string NotificationPreferences { get; set; } = "All";

    [JsonPropertyName("profileImageUrl")]
    public string ProfileImageUrl { get; set; } = string.Empty;
    
    [JsonPropertyName("savedAddresses")]
    public List<string> SavedAddresses { get; set; } = new();
}
