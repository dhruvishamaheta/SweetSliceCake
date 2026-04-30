using SweetSliceCake.Models;

namespace SweetSliceCake.Services;

public static class CouponRules
{
    public static bool IsLive(Offer offer, DateTime utcNow)
    {
        return offer.IsActive;
    }

    public static bool IsEligibleForOffer(Cake? cake, string applicableType)
    {
        if (cake is null)
        {
            return false;
        }

        var normalizedScope = string.IsNullOrWhiteSpace(applicableType) ? "All Cakes" : applicableType.Trim();
        if (normalizedScope.Equals("All Cakes", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        var typeName = cake.TypeCategory?.Name ?? string.Empty;
        var flavorName = cake.FlavorCategory?.Name ?? string.Empty;
        var cakeName = cake.Name ?? string.Empty;

        return normalizedScope switch
        {
            "Wedding Cakes" => typeName.Contains("Wedding", StringComparison.OrdinalIgnoreCase) || typeName.Contains("Bride", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Wedding", StringComparison.OrdinalIgnoreCase),
            "Birthday Cakes" => typeName.Contains("Birthday", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Birthday", StringComparison.OrdinalIgnoreCase),
            "Chocolate Cakes" => flavorName.Contains("Chocolate", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Chocolate", StringComparison.OrdinalIgnoreCase),
            "Cupcakes" => typeName.Contains("Cupcake", StringComparison.OrdinalIgnoreCase) || cakeName.Contains("Cupcake", StringComparison.OrdinalIgnoreCase),
            _ => typeName.Equals(normalizedScope, StringComparison.OrdinalIgnoreCase) || typeName.Contains(normalizedScope, StringComparison.OrdinalIgnoreCase)
        };
    }

    public static decimal CalculateEligibleSubtotal(IEnumerable<CartItem> cartItems, Offer offer)
    {
        return cartItems
            .Where(item => IsEligibleForOffer(item.Cake, offer.ApplicableType))
            .Sum(item => (item.Cake?.Price ?? 0m) * item.Quantity);
    }

    public static decimal CalculateDiscount(IEnumerable<CartItem> cartItems, Offer offer)
    {
        var eligibleSubtotal = CalculateEligibleSubtotal(cartItems, offer);
        if (eligibleSubtotal <= 0)
        {
            return 0m;
        }

        return Math.Round(eligibleSubtotal * (offer.DiscountPercent / 100m), 2);
    }

    public static IReadOnlyCollection<int> GetEligibleCakeIds(IEnumerable<Cake> cakes, Offer? offer)
    {
        if (offer is null)
        {
            return Array.Empty<int>();
        }

        return cakes
            .Where(cake => IsEligibleForOffer(cake, offer.ApplicableType))
            .Select(cake => cake.Id)
            .ToArray();
    }

    public static decimal CalculateDiscountedPrice(decimal price, decimal discountPercent)
    {
        return Math.Round(price - (price * discountPercent / 100m), 2);
    }

    public static string BuildCouponLabel(Offer offer, decimal savings)
    {
        return $"{offer.CouponCode} - {offer.ApplicableType} ({offer.DiscountPercent:0.##}% off, save Rs. {savings:0.00})";
    }
}