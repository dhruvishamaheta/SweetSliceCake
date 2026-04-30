using Microsoft.AspNetCore.Identity;

namespace SweetSliceCake.Models;

public class ApplicationUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string ProfileImageUrl { get; set; } = "https://images.unsplash.com/photo-1438761681033-6461ffad8d80?auto=format&fit=crop&w=400&q=80";
    public DateTime? DateOfBirth { get; set; }
    public string SavedAddressesJson { get; set; } = "[]";
    public string NotificationPreferences { get; set; } = "All";
    public ICollection<Review> Reviews { get; set; } = new List<Review>();
}
