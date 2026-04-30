using System.ComponentModel.DataAnnotations;
using SweetSliceCake.Models;

namespace SweetSliceCake.ViewModels;

public class ProfileViewModel
{
    [Required]
    public string FullName { get; set; } = string.Empty;

    [Phone]
    public string PhoneNumber { get; set; } = string.Empty;

    [EmailAddress]
    [Display(Name = "Email Address")]
    public string EmailAddress { get; set; } = string.Empty;

    [Required]
    public string Address { get; set; } = string.Empty;

    [DataType(DataType.Date)]
    [Display(Name = "Date of Birth")]
    public DateTime? DateOfBirth { get; set; }

    [Display(Name = "Saved Addresses")]
    public string SavedAddressesText { get; set; } = string.Empty;

    [Display(Name = "Notification Preferences")]
    public string NotificationPreferences { get; set; } = "All";

    public string ProfileImageUrl { get; set; } = string.Empty;
    public List<Order> Orders { get; set; } = new();
    public List<WishlistItem> WishlistItems { get; set; } = new();
    public List<ReviewableOrderItemViewModel> ReviewableItems { get; set; } = new();
}
