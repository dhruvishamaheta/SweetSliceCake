using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Models;

namespace SweetSliceCake.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : base(options)
    {
    }

    public DbSet<Cake> Cakes => Set<Cake>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Offer> Offers => Set<Offer>();
    public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();
    public DbSet<CartItem> CartItems => Set<CartItem>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<Review> Reviews => Set<Review>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Cake>()
            .HasOne(c => c.FlavorCategory)
            .WithMany()
            .HasForeignKey(c => c.FlavorCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Cake>()
            .HasOne(c => c.TypeCategory)
            .WithMany()
            .HasForeignKey(c => c.TypeCategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.Entity<Cake>()
            .Property(c => c.StockQuantity)
            .HasDefaultValue(0);

        builder.Entity<Cake>()
            .Property(c => c.LowStockThreshold)
            .HasDefaultValue(5);

        builder.Entity<Cake>()
            .ToTable(t =>
            {
                t.HasCheckConstraint("CK_Cakes_StockQuantity", "[StockQuantity] >= 0");
                t.HasCheckConstraint("CK_Cakes_LowStockThreshold", "[LowStockThreshold] >= 0");
            });

        builder.Entity<WishlistItem>()
            .HasIndex(w => new { w.UserId, w.CakeId })
            .IsUnique();

        builder.Entity<CartItem>()
            .HasIndex(c => new { c.UserId, c.CakeId })
            .IsUnique();

        builder.Entity<Review>()
            .Property(r => r.Comment)
            .HasMaxLength(500);

        builder.Entity<Review>()
            .HasOne(r => r.Cake)
            .WithMany(c => c.Reviews)
            .HasForeignKey(r => r.CakeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Review>()
            .HasOne(r => r.User)
            .WithMany(u => u.Reviews)
            .HasForeignKey(r => r.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Entity<Review>()
            .HasIndex(r => new { r.CakeId, r.IsApproved, r.CreatedAt });

        builder.Entity<Review>()
            .HasIndex(r => new { r.UserId, r.CreatedAt });

        builder.Entity<Review>()
            .ToTable(t => t.HasCheckConstraint("CK_Reviews_Rating", "[Rating] >= 1 AND [Rating] <= 5"));
    }
}
