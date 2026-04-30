using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Data;
using SweetSliceCake.Models;
using SweetSliceCake.Services;
using SweetSliceCake.ViewModels;

namespace SweetSliceCake.Controllers;

[Authorize]
public class CheckoutController : Controller
{
    private readonly ApplicationDbContext _db;

    public CheckoutController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Address()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var user = await _db.Users.FirstAsync(u => u.Id == userId);
        var cartItems = await _db.CartItems
            .Where(c => c.UserId == userId)
            .Include(c => c.Cake)
                .ThenInclude(c => c.TypeCategory)
            .Include(c => c.Cake)
                .ThenInclude(c => c.FlavorCategory)
            .ToListAsync();

        if (!cartItems.Any())
        {
            return RedirectToAction("Index", "Cart");
        }

        var autoCouponCode = HttpContext.Session.GetString("AutoCouponCode") ?? string.Empty;
        var vm = await BuildCheckoutVmAsync(cartItems, user, user.Address, "Cash on Delivery", autoCouponCode);
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Address(CheckoutAddressViewModel vm)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var user = await _db.Users.FirstAsync(u => u.Id == userId);
        vm.CouponCode ??= string.Empty;
        ModelState.Remove(nameof(CheckoutAddressViewModel.CouponCode));

        var cartItems = await _db.CartItems
            .Where(c => c.UserId == userId)
            .Include(c => c.Cake)
                .ThenInclude(c => c.TypeCategory)
            .Include(c => c.Cake)
                .ThenInclude(c => c.FlavorCategory)
            .ToListAsync();

        if (!cartItems.Any())
        {
            return RedirectToAction("Index", "Cart");
        }

        if (vm.Items is not null)
        {
            foreach (var postedItem in vm.Items)
            {
                var cartItem = cartItems.FirstOrDefault(c => c.Id == postedItem.Id);
                if (cartItem is not null && postedItem.Quantity > 0)
                {
                    cartItem.Quantity = postedItem.Quantity;
                }
            }
        }

        if (!ModelState.IsValid)
        {
            var invalidVm = await BuildCheckoutVmAsync(cartItems, user, vm.Address, vm.PaymentMethod, vm.CouponCode);
            return View(invalidVm);
        }

        var stockIssues = cartItems
            .Where(i => i.Cake is null || i.Cake.StockQuantity < i.Quantity)
            .Select(i => new
            {
                CakeName = i.Cake?.Name ?? "Cake",
                Available = i.Cake?.StockQuantity ?? 0
            })
            .ToList();

        if (stockIssues.Count > 0)
        {
            var issueText = string.Join(", ", stockIssues.Select(s => $"{s.CakeName} (available: {s.Available})"));
            ModelState.AddModelError(string.Empty, $"Stock changed for: {issueText}. Please adjust cart quantities.");
            var outOfStockVm = await BuildCheckoutVmAsync(cartItems, user, vm.Address, vm.PaymentMethod, vm.CouponCode);
            return View(outOfStockVm);
        }

        var normalizedCoupon = string.IsNullOrWhiteSpace(vm.CouponCode)
            ? string.Empty
            : vm.CouponCode.Trim().ToUpperInvariant();

        var subtotal = cartItems.Sum(i => (i.Cake?.Price ?? 0m) * i.Quantity);
        var tax = Math.Round(subtotal * 0.05m, 2);
        var selectedOffer = await ResolveApplicableOfferAsync(cartItems, normalizedCoupon);
        var discount = selectedOffer is null ? 0m : CouponRules.CalculateDiscount(cartItems, selectedOffer);

        if (!string.IsNullOrWhiteSpace(normalizedCoupon) && selectedOffer is null)
        {
            ModelState.AddModelError(nameof(CheckoutAddressViewModel.CouponCode), "Coupon is invalid, expired, or not applicable to the current cart.");
            var invalidCouponVm = await BuildCheckoutVmAsync(cartItems, user, vm.Address, vm.PaymentMethod, vm.CouponCode);
            invalidCouponVm.CouponApplied = false;
            invalidCouponVm.CouponMessage = "Coupon is invalid, expired, or not applicable to the current cart.";
            return View(invalidCouponVm);
        }

        if (!string.IsNullOrWhiteSpace(normalizedCoupon))
        {
            HttpContext.Session.SetString("AutoCouponCode", normalizedCoupon);
        }

        var shippingAddress = string.IsNullOrWhiteSpace(vm.Address)
            ? user.Address
            : vm.Address;

        return await CreateOrderFromCartAsync(cartItems, user, shippingAddress, vm.PaymentMethod, discount);
    }

    private async Task<IActionResult> CreateOrderFromCartAsync(List<CartItem> cartItems, ApplicationUser user, string shippingAddress, string paymentMethod, decimal discount)
    {
        var userId = user.Id;
        var subtotal = cartItems.Sum(i => (i.Cake?.Price ?? 0m) * i.Quantity);
        var tax = Math.Round(subtotal * 0.05m, 2);
        var order = new Order
        {
            UserId = userId,
            OrderNumber = $"SSC-{DateTime.UtcNow:yyyyMMddHHmmss}",
            OrderedOn = DateTime.UtcNow,
            ShippingAddress = shippingAddress,
            PaymentMethod = paymentMethod,
            Subtotal = subtotal,
            Tax = tax,
            DiscountAmount = discount,
            Total = subtotal + tax - discount,
            Status = "Placed"
        };

        foreach (var item in cartItems)
        {
            if (item.Cake is not null)
            {
                item.Cake.StockQuantity -= item.Quantity;
            }

            order.Items.Add(new OrderItem
            {
                CakeId = item.CakeId,
                CakeName = item.Cake?.Name ?? "Cake",
                UnitPrice = item.Cake?.Price ?? 0m,
                Quantity = item.Quantity,
                CustomMessage = item.CustomMessage
            });
        }

        _db.Orders.Add(order);
        _db.CartItems.RemoveRange(cartItems);
        await _db.SaveChangesAsync();

        return RedirectToAction(nameof(Completed), new { orderNumber = order.OrderNumber });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplyCoupon(CheckoutAddressViewModel vm)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var user = await _db.Users.FirstAsync(u => u.Id == userId);

        ModelState.Remove(nameof(CheckoutAddressViewModel.Address));
        ModelState.Remove(nameof(CheckoutAddressViewModel.PaymentMethod));

        var cartItems = await _db.CartItems
            .Where(c => c.UserId == userId)
            .Include(c => c.Cake)
                .ThenInclude(c => c.TypeCategory)
            .Include(c => c.Cake)
                .ThenInclude(c => c.FlavorCategory)
            .ToListAsync();

        if (!cartItems.Any())
        {
            return RedirectToAction("Index", "Cart");
        }

        if (vm.Items is not null)
        {
            foreach (var postedItem in vm.Items)
            {
                var cartItem = cartItems.FirstOrDefault(c => c.Id == postedItem.Id);
                if (cartItem is not null && postedItem.Quantity > 0)
                {
                    cartItem.Quantity = postedItem.Quantity;
                }
            }
        }

        var normalizedCoupon = string.IsNullOrWhiteSpace(vm.CouponCode)
            ? string.Empty
            : vm.CouponCode.Trim().ToUpperInvariant();

        var checkoutVm = await BuildCheckoutVmAsync(cartItems, user, vm.Address, vm.PaymentMethod, normalizedCoupon);

        if (string.IsNullOrWhiteSpace(normalizedCoupon))
        {
            checkoutVm.CouponMessage = string.Empty;
            checkoutVm.CouponApplied = false;
            return View("Address", checkoutVm);
        }

        if (!checkoutVm.CouponApplied)
        {
            ModelState.AddModelError(nameof(CheckoutAddressViewModel.CouponCode), "Coupon is invalid, expired, or not applicable to the current cart.");
            checkoutVm.CouponApplied = false;
            checkoutVm.CouponMessage = "Coupon is invalid, expired, or not applicable to the current cart.";
            return View("Address", checkoutVm);
        }

        HttpContext.Session.SetString("AutoCouponCode", normalizedCoupon);
        checkoutVm.CouponMessage = $"Coupon applied. You saved Rs. {checkoutVm.Discount:0.00}.";
        checkoutVm.CouponApplied = true;
        return View("Address", checkoutVm);
    }

    public IActionResult Payment()
    {
        return RedirectToAction(nameof(Address));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Payment(CheckoutPaymentViewModel vm)
    {
        return RedirectToAction(nameof(Address));
    }

    public IActionResult Confirm()
    {
        return RedirectToAction(nameof(Address));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PlaceOrder(CheckoutAddressViewModel vm)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        var user = await _db.Users.FirstAsync(u => u.Id == userId);
        vm.CouponCode ??= string.Empty;

        var cartItems = await _db.CartItems
            .Where(c => c.UserId == userId)
            .Include(c => c.Cake)
                .ThenInclude(c => c.TypeCategory)
            .Include(c => c.Cake)
                .ThenInclude(c => c.FlavorCategory)
            .ToListAsync();

        if (!cartItems.Any())
        {
            return RedirectToAction("Index", "Cart");
        }

        if (!string.IsNullOrWhiteSpace(vm.CouponCode))
        {
            var normalizedCoupon = vm.CouponCode.Trim().ToUpperInvariant();
            var selectedOffer = await ResolveApplicableOfferAsync(cartItems, normalizedCoupon);
            if (selectedOffer is null)
            {
                var checkoutVm = await BuildCheckoutVmAsync(cartItems, user, vm.Address, vm.PaymentMethod, string.Empty);
                ModelState.AddModelError(nameof(CheckoutAddressViewModel.CouponCode), "Coupon is invalid, expired, or not applicable to the current cart.");
                checkoutVm.CouponMessage = "Coupon is invalid, expired, or not applicable to the current cart.";
                checkoutVm.CouponApplied = false;
                return View("Address", checkoutVm);
            }

            HttpContext.Session.SetString("AutoCouponCode", normalizedCoupon);
        }

        var shippingAddress = string.IsNullOrWhiteSpace(vm.Address)
            ? user.Address
            : vm.Address;

        var normalizedCouponCode = string.IsNullOrWhiteSpace(vm.CouponCode)
            ? string.Empty
            : vm.CouponCode.Trim().ToUpperInvariant();

        var selectedCoupon = await ResolveApplicableOfferAsync(cartItems, normalizedCouponCode);
        var discount = selectedCoupon is null ? 0m : CouponRules.CalculateDiscount(cartItems, selectedCoupon);

        return await CreateOrderFromCartAsync(cartItems, user, shippingAddress, vm.PaymentMethod, discount);
    }

    public async Task<IActionResult> Completed(string orderNumber)
    {
        var order = await _db.Orders
            .Include(o => o.Items)
            .FirstOrDefaultAsync(o => o.OrderNumber == orderNumber);
        if (order is null)
        {
            return RedirectToAction("Index", "Home");
        }

        ViewData["OrderConfirmationMessage"] = $"Order {order.OrderNumber} has been placed successfully.";

        return View(new CheckoutCompleteViewModel
        {
            OrderNumber = order.OrderNumber,
            OrderedOn = order.OrderedOn,
            PaymentMethod = order.PaymentMethod,
            ShippingAddress = order.ShippingAddress,
            Items = order.Items.ToList(),
            Subtotal = order.Subtotal,
            Tax = order.Tax,
            Discount = order.DiscountAmount,
            Total = order.Total
        });
    }

    private async Task<CheckoutAddressViewModel> BuildCheckoutVmAsync(List<CartItem> cartItems, ApplicationUser user, string address, string paymentMethod, string couponCode)
    {
        var subtotal = cartItems.Sum(i => (i.Cake?.Price ?? 0m) * i.Quantity);
        var tax = Math.Round(subtotal * 0.05m, 2);
        var normalizedCoupon = string.IsNullOrWhiteSpace(couponCode) ? string.Empty : couponCode.Trim().ToUpperInvariant();
        var liveOffers = await _db.Offers
            .AsNoTracking()
            .Where(o => o.IsActive)
            .ToListAsync();

        var applicableOffers = liveOffers
            .Where(o => CouponRules.CalculateDiscount(cartItems, o) > 0m)
            .OrderByDescending(o => CouponRules.CalculateDiscount(cartItems, o))
            .ThenBy(o => o.CouponCode)
            .ToList();

        var selectedOffer = applicableOffers.FirstOrDefault(o => o.CouponCode == normalizedCoupon);
        var discount = selectedOffer is null ? 0m : CouponRules.CalculateDiscount(cartItems, selectedOffer);

        var availableCoupons = applicableOffers
            .Select(o => new SelectListItem
            {
                Value = o.CouponCode,
                Text = CouponRules.BuildCouponLabel(o, CouponRules.CalculateDiscount(cartItems, o)),
                Selected = o.CouponCode == normalizedCoupon
            })
            .ToList();

        var displayName = string.IsNullOrWhiteSpace(user.FullName)
            ? (user.UserName ?? "Customer")
            : user.FullName;

        var shippingAddress = string.IsNullOrWhiteSpace(address)
            ? user.Address
            : address;

        return new CheckoutAddressViewModel
        {
            CustomerFullName = displayName,
            CustomerPhoneNumber = user.PhoneNumber ?? string.Empty,
            Address = shippingAddress,
            PaymentMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "Cash on Delivery" : paymentMethod,
            CouponCode = normalizedCoupon,
            Items = cartItems,
            Subtotal = subtotal,
            Tax = tax,
            Discount = discount,
            Total = subtotal + tax - discount,
            CouponMessage = string.Empty,
            CouponApplied = selectedOffer is not null && discount > 0,
            AvailableCoupons = availableCoupons.Count > 0
                ? new List<SelectListItem>
                {
                    new SelectListItem { Value = string.Empty, Text = "Choose an eligible coupon" }
                }
                .Concat(availableCoupons)
                .ToList()
                : new List<SelectListItem>
                {
                    new SelectListItem { Value = string.Empty, Text = "No eligible coupons for this cart", Disabled = true }
                }
        };
    }

    private async Task<Offer?> ResolveApplicableOfferAsync(List<CartItem> cartItems, string couponCode)
    {
        if (string.IsNullOrWhiteSpace(couponCode))
        {
            return null;
        }

        var normalized = couponCode.Trim().ToUpperInvariant();
        var liveOffers = await _db.Offers
            .AsNoTracking()
            .Where(o => o.IsActive)
            .ToListAsync();

        var selectedOffer = liveOffers.FirstOrDefault(o => o.CouponCode == normalized);
        if (selectedOffer is null)
        {
            return null;
        }

        var discount = CouponRules.CalculateDiscount(cartItems, selectedOffer);
        return discount > 0m ? selectedOffer : null;
    }
}
