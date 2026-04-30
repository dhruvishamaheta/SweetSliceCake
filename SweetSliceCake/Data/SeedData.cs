using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SweetSliceCake.Models;

namespace SweetSliceCake.Data;

public static class SeedData
{
    public static async Task InitializeAsync(IServiceProvider services)
    {
        var context = services.GetRequiredService<ApplicationDbContext>();
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();

        await ApplyMigrationsSafelyAsync(context);
        await EnsureSqlServerIdentityTablesAsync(context);
        await EnsureSqlServerAppTablesAsync(context);
        await EnsureContactMessageColumnsAsync(context);
        await EnsureAspNetUserColumnsAsync(context);
        await EnsureCartAndOrderItemColumnsAsync(context);
        await EnsureReviewSchemaAsync(context);
        await EnsureCakeStockColumnsAsync(context);
        await EnsureOfferColumnsAsync(context);

        var allowedFlavors = new[]
        {
            "Chocolate", "Vanila", "Strawberry", "Black Forest", "Red Velvet"
        };

        var allowedTypes = new[]
        {
            "Birthday", "Anniversary", "Ring Ceremony", "Graduation Cake", "Bride Tobe Cake", "Festival", "Baby Shower", "Corporate Event"
        };

        if (!await roleManager.RoleExistsAsync("Admin"))
        {
            await roleManager.CreateAsync(new IdentityRole("Admin"));
        }

        if (!await roleManager.RoleExistsAsync("Customer"))
        {
            await roleManager.CreateAsync(new IdentityRole("Customer"));
        }

        const string adminEmail = "admin@sweetslicecake.com";
        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                FullName = "Shop Admin",
                Address = "14 Cocoa Street, Delhi",
                EmailConfirmed = true
            };

            await userManager.CreateAsync(admin, "Admin@123");
            await userManager.AddToRoleAsync(admin, "Admin");
        }
        else if (!admin.EmailConfirmed)
        {
            admin.EmailConfirmed = true;
            await userManager.UpdateAsync(admin);
        }

        var customerUsers = await EnsureCustomerUsersAsync(userManager);

        await SyncCatalogAsync(context, allowedFlavors, allowedTypes);
        await SeedUserSideDataAsync(context, customerUsers);

        if (!context.Offers.Any())
        {
            context.Offers.AddRange(
                new Offer
                {
                    Title = "Welcome to SweetSlice",
                    Description = "Get 10% off on your order",
                    CouponCode = "WELCOME10",
                    ApplicableType = "All Cakes",
                    DiscountPercent = 10,
                    StartsOn = DateTime.UtcNow.AddDays(-30),
                    EndsOn = DateTime.UtcNow.AddDays(365),
                    IsActive = true
                },
                new Offer
                {
                    Title = "Chocolate Lovers Week",
                    Description = "Flat 20% on all chocolate cakes",
                    CouponCode = "CHOCO20",
                    ApplicableType = "Chocolate Cakes",
                    DiscountPercent = 20,
                    StartsOn = DateTime.UtcNow.AddDays(-3),
                    EndsOn = DateTime.UtcNow.AddDays(7),
                    IsActive = true
                },
                new Offer
                {
                    Title = "Wedding Grand Offer",
                    Description = "15% off on wedding collection",
                    CouponCode = "WED15",
                    ApplicableType = "Wedding Cakes",
                    DiscountPercent = 15,
                    StartsOn = DateTime.UtcNow.AddDays(-2),
                    EndsOn = DateTime.UtcNow.AddDays(10),
                    IsActive = true
                },
                new Offer
                {
                    Title = "Birthday Celebration Offer",
                    Description = "10% off on birthday cakes",
                    CouponCode = "CUP10",
                    ApplicableType = "Birthday Cakes",
                    DiscountPercent = 10,
                    StartsOn = DateTime.UtcNow.AddDays(-1),
                    EndsOn = DateTime.UtcNow.AddDays(15),
                    IsActive = true
                },
                new Offer
                {
                    Title = "Festival Special",
                    Description = "Exclusive 12% discount on all orders",
                    CouponCode = "FEST12",
                    ApplicableType = "All Cakes",
                    DiscountPercent = 12,
                    StartsOn = DateTime.UtcNow.AddDays(-5),
                    EndsOn = DateTime.UtcNow.AddDays(30),
                    IsActive = true
                },
                new Offer
                {
                    Title = "Cupcake Mania",
                    Description = "18% off on all cupcakes",
                    CouponCode = "CUPCAKE18",
                    ApplicableType = "Cupcakes",
                    DiscountPercent = 18,
                    StartsOn = DateTime.UtcNow.AddDays(-7),
                    EndsOn = DateTime.UtcNow.AddDays(14),
                    IsActive = true
                });
            await context.SaveChangesAsync();
        }

        if (!context.ContactMessages.Any())
        {
            context.ContactMessages.AddRange(
                new ContactMessage
                {
                    Name = "Riya Sharma",
                    Email = "riya@example.com",
                    Message = "Can I get an eggless red velvet cake for 25 March?",
                    SentOn = DateTime.UtcNow.AddDays(-2),
                    IsResolved = false
                },
                new ContactMessage
                {
                    Name = "Arjun Mehta",
                    Email = "arjun@example.com",
                    Message = "Do you provide same-day delivery for office events?",
                    SentOn = DateTime.UtcNow.AddDays(-1),
                    IsResolved = false
                });

            await context.SaveChangesAsync();
        }
    }

    private static async Task ApplyMigrationsSafelyAsync(ApplicationDbContext context)
    {
        try
        {
            await context.Database.MigrateAsync();
        }
        catch (Exception ex) when (context.Database.IsSqlServer() && ex.Message.Contains("There is already an object named", StringComparison.OrdinalIgnoreCase))
        {
            await EnsureSqlServerIdentityTablesAsync(context);
            await EnsureSqlServerAppTablesAsync(context);
            await BaselineExistingSqlServerDatabaseAsync(context);
            await context.Database.MigrateAsync();
        }
    }

    private static async Task EnsureSqlServerAppTablesAsync(ApplicationDbContext context)
    {
        if (!context.Database.IsSqlServer())
        {
            return;
        }

        await context.Database.ExecuteSqlRawAsync(@"
            IF OBJECT_ID(N'[Categories]', N'U') IS NULL
            BEGIN
                CREATE TABLE [Categories] (
                    [Id] int NOT NULL IDENTITY,
                    [Name] nvarchar(max) NOT NULL,
                    [Group] nvarchar(max) NOT NULL,
                    CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
                );
            END;

            IF OBJECT_ID(N'[ContactMessages]', N'U') IS NULL
            BEGIN
                CREATE TABLE [ContactMessages] (
                    [Id] int NOT NULL IDENTITY,
                    [Name] nvarchar(max) NOT NULL,
                    [Email] nvarchar(max) NOT NULL,
                    [Message] nvarchar(max) NOT NULL,
                    [SentOn] datetime2 NOT NULL,
                    [AdminReply] nvarchar(max) NOT NULL,
                    [RepliedOn] datetime2 NULL,
                    [IsResolved] bit NOT NULL,
                    CONSTRAINT [PK_ContactMessages] PRIMARY KEY ([Id])
                );
            END;

            IF OBJECT_ID(N'[Offers]', N'U') IS NULL
            BEGIN
                CREATE TABLE [Offers] (
                    [Id] int NOT NULL IDENTITY,
                    [Title] nvarchar(max) NOT NULL,
                    [Description] nvarchar(max) NOT NULL,
                    [CouponCode] nvarchar(max) NOT NULL,
                    [DiscountPercent] decimal(18,2) NOT NULL,
                    [StartsOn] datetime2 NOT NULL,
                    [EndsOn] datetime2 NOT NULL,
                    [IsActive] bit NOT NULL,
                    CONSTRAINT [PK_Offers] PRIMARY KEY ([Id])
                );
            END;

            IF OBJECT_ID(N'[Cakes]', N'U') IS NULL
            BEGIN
                CREATE TABLE [Cakes] (
                    [Id] int NOT NULL IDENTITY,
                    [Name] nvarchar(max) NOT NULL,
                    [Description] nvarchar(max) NOT NULL,
                    [Price] decimal(18,2) NOT NULL,
                    [ImageUrl] nvarchar(max) NOT NULL,
                    [FlavorCategoryId] int NOT NULL,
                    [TypeCategoryId] int NOT NULL,
                    [StockQuantity] int NOT NULL DEFAULT 0,
                    [LowStockThreshold] int NOT NULL DEFAULT 5,
                    [IsOffer] bit NOT NULL,
                    [IsNewArrival] bit NOT NULL,
                    [PopularityScore] int NOT NULL,
                    CONSTRAINT [PK_Cakes] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_Cakes_Categories_FlavorCategoryId] FOREIGN KEY ([FlavorCategoryId]) REFERENCES [Categories] ([Id]),
                    CONSTRAINT [FK_Cakes_Categories_TypeCategoryId] FOREIGN KEY ([TypeCategoryId]) REFERENCES [Categories] ([Id])
                );
            END;

            IF OBJECT_ID(N'[Orders]', N'U') IS NULL
            BEGIN
                CREATE TABLE [Orders] (
                    [Id] int NOT NULL IDENTITY,
                    [OrderNumber] nvarchar(max) NOT NULL,
                    [UserId] nvarchar(450) NOT NULL,
                    [OrderedOn] datetime2 NOT NULL,
                    [ShippingAddress] nvarchar(max) NOT NULL,
                    [PaymentMethod] nvarchar(max) NOT NULL,
                    [Subtotal] decimal(18,2) NOT NULL,
                    [Tax] decimal(18,2) NOT NULL,
                    [DiscountAmount] decimal(18,2) NOT NULL,
                    [Total] decimal(18,2) NOT NULL,
                    [Status] nvarchar(max) NOT NULL,
                    CONSTRAINT [PK_Orders] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_Orders_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
                );
            END;

            IF OBJECT_ID(N'[OrderItems]', N'U') IS NULL
            BEGIN
                CREATE TABLE [OrderItems] (
                    [Id] int NOT NULL IDENTITY,
                    [OrderId] int NOT NULL,
                    [CakeId] int NOT NULL,
                    [CakeName] nvarchar(max) NOT NULL,
                    [UnitPrice] decimal(18,2) NOT NULL,
                    [Quantity] int NOT NULL,
                    [CustomMessage] nvarchar(max) NOT NULL,
                    CONSTRAINT [PK_OrderItems] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_OrderItems_Cakes_CakeId] FOREIGN KEY ([CakeId]) REFERENCES [Cakes] ([Id]) ON DELETE CASCADE,
                    CONSTRAINT [FK_OrderItems_Orders_OrderId] FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id]) ON DELETE CASCADE
                );
            END;

            IF OBJECT_ID(N'[CartItems]', N'U') IS NULL
            BEGIN
                CREATE TABLE [CartItems] (
                    [Id] int NOT NULL IDENTITY,
                    [UserId] nvarchar(450) NOT NULL,
                    [CakeId] int NOT NULL,
                    [Quantity] int NOT NULL,
                    [CustomMessage] nvarchar(max) NOT NULL,
                    CONSTRAINT [PK_CartItems] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_CartItems_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
                    CONSTRAINT [FK_CartItems_Cakes_CakeId] FOREIGN KEY ([CakeId]) REFERENCES [Cakes] ([Id]) ON DELETE CASCADE
                );
            END;

            IF OBJECT_ID(N'[WishlistItems]', N'U') IS NULL
            BEGIN
                CREATE TABLE [WishlistItems] (
                    [Id] int NOT NULL IDENTITY,
                    [UserId] nvarchar(450) NOT NULL,
                    [CakeId] int NOT NULL,
                    CONSTRAINT [PK_WishlistItems] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_WishlistItems_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
                    CONSTRAINT [FK_WishlistItems_Cakes_CakeId] FOREIGN KEY ([CakeId]) REFERENCES [Cakes] ([Id]) ON DELETE CASCADE
                );
            END;

            IF OBJECT_ID(N'[Reviews]', N'U') IS NULL
            BEGIN
                CREATE TABLE [Reviews] (
                    [ReviewId] int NOT NULL IDENTITY,
                    [CakeId] int NOT NULL,
                    [UserId] nvarchar(450) NOT NULL,
                    [Rating] int NOT NULL,
                    [Comment] nvarchar(500) NOT NULL,
                    [CreatedAt] datetime2 NOT NULL,
                    [IsApproved] bit NOT NULL,
                    CONSTRAINT [PK_Reviews] PRIMARY KEY ([ReviewId]),
                    CONSTRAINT [CK_Reviews_Rating] CHECK ([Rating] >= 1 AND [Rating] <= 5),
                    CONSTRAINT [FK_Reviews_Cakes_CakeId] FOREIGN KEY ([CakeId]) REFERENCES [Cakes] ([Id]) ON DELETE CASCADE,
                    CONSTRAINT [FK_Reviews_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
                );
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_Cakes_FlavorCategoryId' AND [object_id] = OBJECT_ID(N'[Cakes]'))
            BEGIN
                CREATE INDEX [IX_Cakes_FlavorCategoryId] ON [Cakes] ([FlavorCategoryId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_Cakes_TypeCategoryId' AND [object_id] = OBJECT_ID(N'[Cakes]'))
            BEGIN
                CREATE INDEX [IX_Cakes_TypeCategoryId] ON [Cakes] ([TypeCategoryId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_Orders_UserId' AND [object_id] = OBJECT_ID(N'[Orders]'))
            BEGIN
                CREATE INDEX [IX_Orders_UserId] ON [Orders] ([UserId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_OrderItems_OrderId' AND [object_id] = OBJECT_ID(N'[OrderItems]'))
            BEGIN
                CREATE INDEX [IX_OrderItems_OrderId] ON [OrderItems] ([OrderId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_OrderItems_CakeId' AND [object_id] = OBJECT_ID(N'[OrderItems]'))
            BEGIN
                CREATE INDEX [IX_OrderItems_CakeId] ON [OrderItems] ([CakeId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_CartItems_CakeId' AND [object_id] = OBJECT_ID(N'[CartItems]'))
            BEGIN
                CREATE INDEX [IX_CartItems_CakeId] ON [CartItems] ([CakeId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_CartItems_UserId_CakeId' AND [object_id] = OBJECT_ID(N'[CartItems]'))
            BEGIN
                CREATE UNIQUE INDEX [IX_CartItems_UserId_CakeId] ON [CartItems] ([UserId], [CakeId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_WishlistItems_CakeId' AND [object_id] = OBJECT_ID(N'[WishlistItems]'))
            BEGIN
                CREATE INDEX [IX_WishlistItems_CakeId] ON [WishlistItems] ([CakeId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_WishlistItems_UserId_CakeId' AND [object_id] = OBJECT_ID(N'[WishlistItems]'))
            BEGIN
                CREATE UNIQUE INDEX [IX_WishlistItems_UserId_CakeId] ON [WishlistItems] ([UserId], [CakeId]);
            END;

            IF COL_LENGTH('Cakes', 'StockQuantity') IS NULL
            BEGIN
                ALTER TABLE [Cakes] ADD [StockQuantity] int NOT NULL CONSTRAINT [DF_Cakes_StockQuantity] DEFAULT 0;
            END;

            IF COL_LENGTH('Cakes', 'LowStockThreshold') IS NULL
            BEGIN
                ALTER TABLE [Cakes] ADD [LowStockThreshold] int NOT NULL CONSTRAINT [DF_Cakes_LowStockThreshold] DEFAULT 5;
            END;

            IF OBJECT_ID(N'[Cakes]', N'U') IS NOT NULL
               AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Cakes_StockQuantity')
            BEGIN
                ALTER TABLE [Cakes] WITH CHECK ADD CONSTRAINT [CK_Cakes_StockQuantity] CHECK ([StockQuantity] >= 0);
            END;

            IF OBJECT_ID(N'[Cakes]', N'U') IS NOT NULL
               AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Cakes_LowStockThreshold')
            BEGIN
                ALTER TABLE [Cakes] WITH CHECK ADD CONSTRAINT [CK_Cakes_LowStockThreshold] CHECK ([LowStockThreshold] >= 0);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_Reviews_CakeId_IsApproved_CreatedAt' AND [object_id] = OBJECT_ID(N'[Reviews]'))
            BEGIN
                CREATE INDEX [IX_Reviews_CakeId_IsApproved_CreatedAt] ON [Reviews] ([CakeId], [IsApproved], [CreatedAt]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_Reviews_UserId_CreatedAt' AND [object_id] = OBJECT_ID(N'[Reviews]'))
            BEGIN
                CREATE INDEX [IX_Reviews_UserId_CreatedAt] ON [Reviews] ([UserId], [CreatedAt]);
            END;

            IF OBJECT_ID(N'[Reviews]', N'U') IS NOT NULL
               AND NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE [name] = N'CK_Reviews_Rating')
            BEGIN
                ALTER TABLE [Reviews] WITH CHECK ADD CONSTRAINT [CK_Reviews_Rating] CHECK ([Rating] >= 1 AND [Rating] <= 5);
            END;
        ");
    }

    private static async Task EnsureSqlServerIdentityTablesAsync(ApplicationDbContext context)
    {
        if (!context.Database.IsSqlServer())
        {
            return;
        }

        await context.Database.ExecuteSqlRawAsync(@"
            IF OBJECT_ID(N'[AspNetRoles]', N'U') IS NULL
            BEGIN
                CREATE TABLE [AspNetRoles] (
                    [Id] nvarchar(450) NOT NULL,
                    [Name] nvarchar(256) NULL,
                    [NormalizedName] nvarchar(256) NULL,
                    [ConcurrencyStamp] nvarchar(max) NULL,
                    CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
                );
            END;

            IF OBJECT_ID(N'[AspNetUsers]', N'U') IS NULL
            BEGIN
                CREATE TABLE [AspNetUsers] (
                    [Id] nvarchar(450) NOT NULL,
                    [FullName] nvarchar(max) NOT NULL,
                    [Address] nvarchar(max) NOT NULL,
                    [ProfileImageUrl] nvarchar(max) NOT NULL,
                    [DateOfBirth] datetime2 NULL,
                    [SavedAddressesJson] nvarchar(max) NOT NULL,
                    [NotificationPreferences] nvarchar(max) NOT NULL,
                    [UserName] nvarchar(256) NULL,
                    [NormalizedUserName] nvarchar(256) NULL,
                    [Email] nvarchar(256) NULL,
                    [NormalizedEmail] nvarchar(256) NULL,
                    [EmailConfirmed] bit NOT NULL,
                    [PasswordHash] nvarchar(max) NULL,
                    [SecurityStamp] nvarchar(max) NULL,
                    [ConcurrencyStamp] nvarchar(max) NULL,
                    [PhoneNumber] nvarchar(max) NULL,
                    [PhoneNumberConfirmed] bit NOT NULL,
                    [TwoFactorEnabled] bit NOT NULL,
                    [LockoutEnd] datetimeoffset NULL,
                    [LockoutEnabled] bit NOT NULL,
                    [AccessFailedCount] int NOT NULL,
                    CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
                );
            END;

            IF OBJECT_ID(N'[AspNetRoleClaims]', N'U') IS NULL
            BEGIN
                CREATE TABLE [AspNetRoleClaims] (
                    [Id] int NOT NULL IDENTITY,
                    [RoleId] nvarchar(450) NOT NULL,
                    [ClaimType] nvarchar(max) NULL,
                    [ClaimValue] nvarchar(max) NULL,
                    CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
                );
            END;

            IF OBJECT_ID(N'[AspNetUserClaims]', N'U') IS NULL
            BEGIN
                CREATE TABLE [AspNetUserClaims] (
                    [Id] int NOT NULL IDENTITY,
                    [UserId] nvarchar(450) NOT NULL,
                    [ClaimType] nvarchar(max) NULL,
                    [ClaimValue] nvarchar(max) NULL,
                    CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
                    CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
                );
            END;

            IF OBJECT_ID(N'[AspNetUserLogins]', N'U') IS NULL
            BEGIN
                CREATE TABLE [AspNetUserLogins] (
                    [LoginProvider] nvarchar(450) NOT NULL,
                    [ProviderKey] nvarchar(450) NOT NULL,
                    [ProviderDisplayName] nvarchar(max) NULL,
                    [UserId] nvarchar(450) NOT NULL,
                    CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
                    CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
                );
            END;

            IF OBJECT_ID(N'[AspNetUserRoles]', N'U') IS NULL
            BEGIN
                CREATE TABLE [AspNetUserRoles] (
                    [UserId] nvarchar(450) NOT NULL,
                    [RoleId] nvarchar(450) NOT NULL,
                    CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
                    CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
                    CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
                );
            END;

            IF OBJECT_ID(N'[AspNetUserTokens]', N'U') IS NULL
            BEGIN
                CREATE TABLE [AspNetUserTokens] (
                    [UserId] nvarchar(450) NOT NULL,
                    [LoginProvider] nvarchar(450) NOT NULL,
                    [Name] nvarchar(450) NOT NULL,
                    [Value] nvarchar(max) NULL,
                    CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
                    CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
                );
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'RoleNameIndex' AND [object_id] = OBJECT_ID(N'[AspNetRoles]'))
            BEGIN
                CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL;
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'EmailIndex' AND [object_id] = OBJECT_ID(N'[AspNetUsers]'))
            BEGIN
                CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'UserNameIndex' AND [object_id] = OBJECT_ID(N'[AspNetUsers]'))
            BEGIN
                CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_AspNetRoleClaims_RoleId' AND [object_id] = OBJECT_ID(N'[AspNetRoleClaims]'))
            BEGIN
                CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_AspNetUserClaims_UserId' AND [object_id] = OBJECT_ID(N'[AspNetUserClaims]'))
            BEGIN
                CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_AspNetUserLogins_UserId' AND [object_id] = OBJECT_ID(N'[AspNetUserLogins]'))
            BEGIN
                CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
            END;

            IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE [name] = N'IX_AspNetUserRoles_RoleId' AND [object_id] = OBJECT_ID(N'[AspNetUserRoles]'))
            BEGIN
                CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
            END;
        ");
    }

    private static async Task BaselineExistingSqlServerDatabaseAsync(ApplicationDbContext context)
    {
        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();

        int knownAppTableCount;
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = @"
                SELECT COUNT(*)
                FROM sys.tables
                WHERE [name] IN (
                    'AspNetRoles',
                    'AspNetUsers',
                    'AspNetRoleClaims',
                    'AspNetUserClaims',
                    'AspNetUserLogins',
                    'AspNetUserRoles',
                    'AspNetUserTokens',
                    'Cakes',
                    'Categories',
                    'Offers',
                    'Orders',
                    'OrderItems',
                    'CartItems',
                    'WishlistItems',
                    'Reviews',
                    'ContactMessages'
                )
            ";

            knownAppTableCount = Convert.ToInt32(await command.ExecuteScalarAsync());
        }
        finally
        {
            await connection.CloseAsync();
        }

        if (knownAppTableCount < 16)
        {
            return;
        }

        await context.Database.ExecuteSqlRawAsync(@"
            IF OBJECT_ID(N'[__EFMigrationsHistory]', N'U') IS NULL
            BEGIN
                CREATE TABLE [__EFMigrationsHistory] (
                    [MigrationId] nvarchar(150) NOT NULL,
                    [ProductVersion] nvarchar(32) NOT NULL,
                    CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
                );
            END
        ");

        var firstMigrationId = context.Database.GetMigrations().FirstOrDefault();
        if (string.IsNullOrWhiteSpace(firstMigrationId))
        {
            return;
        }

        await context.Database.ExecuteSqlInterpolatedAsync($@"
            IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = {firstMigrationId})
            BEGIN
                INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
                VALUES ({firstMigrationId}, {"8.0.3"});
            END
        ");
    }

    private static async Task SyncCatalogAsync(ApplicationDbContext context, IReadOnlyList<string> allowedFlavors, IReadOnlyList<string> allowedTypes)
    {
        var existingFlavorNames = await context.Categories
            .Where(c => c.Group == "Flavor")
            .Select(c => c.Name)
            .ToListAsync();

        var existingTypeNames = await context.Categories
            .Where(c => c.Group == "Type")
            .Select(c => c.Name)
            .ToListAsync();

        var newFlavorCategories = allowedFlavors
            .Where(name => !existingFlavorNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            .Select(name => new Category { Name = name, Group = "Flavor" })
            .ToList();

        var newTypeCategories = allowedTypes
            .Where(name => !existingTypeNames.Contains(name, StringComparer.OrdinalIgnoreCase))
            .Select(name => new Category { Name = name, Group = "Type" })
            .ToList();

        if (newFlavorCategories.Count > 0 || newTypeCategories.Count > 0)
        {
            context.Categories.AddRange(newFlavorCategories);
            context.Categories.AddRange(newTypeCategories);
            await context.SaveChangesAsync();
        }

        if (await context.Cakes.AnyAsync())
        {
            // Keep admin/user changes; only seed cakes once when table is empty.
            return;
        }

        var flavors = await context.Categories
            .Where(c => c.Group == "Flavor")
            .OrderBy(c => c.Name)
            .ToListAsync();

        var types = await context.Categories
            .Where(c => c.Group == "Type")
            .OrderBy(c => c.Name)
            .ToListAsync();

        var imagePool = new[]
        {
            "https://images.unsplash.com/photo-1578985545062-69928b1d9587?auto=format&fit=crop&w=1600&q=90",
            "https://images.unsplash.com/photo-1621303837174-89787a7d4729?auto=format&fit=crop&w=1600&q=90",
            "https://images.unsplash.com/photo-1559622214-f8a9850965bb?auto=format&fit=crop&w=1600&q=90",
            "https://images.unsplash.com/photo-1563729784474-d77dbb933a9e?auto=format&fit=crop&w=1600&q=90",
            "https://images.unsplash.com/photo-1464349095431-e9a21285b5f3?auto=format&fit=crop&w=1600&q=90",
            "https://images.unsplash.com/photo-1606890737304-57a1ca8a5b62?auto=format&fit=crop&w=1600&q=90",
            "https://images.unsplash.com/photo-1535141192574-5d4897c12636?auto=format&fit=crop&w=1600&q=90",
            "https://images.unsplash.com/photo-1562440499-64c9a111f713?auto=format&fit=crop&w=1600&q=90",
            "https://images.unsplash.com/photo-1586985289688-ca3cf47d3e6e?auto=format&fit=crop&w=1600&q=90",
            "https://images.unsplash.com/photo-1488477304112-4944851de03d?auto=format&fit=crop&w=1600&q=90"
        };

        var cakeIndex = 1;

        foreach (var type in types)
        {
            foreach (var flavor in flavors)
            {
                context.Cakes.Add(new Cake
                {
                    Name = $"{flavor.Name} {type.Name} Cake",
                    Description = $"Premium {flavor.Name.ToLowerInvariant()} cake crafted for {type.Name.ToLowerInvariant()} celebrations.",
                    Price = 500 + (cakeIndex * 20),
                    ImageUrl = imagePool[(cakeIndex - 1) % imagePool.Length],
                    FlavorCategoryId = flavor.Id,
                    TypeCategoryId = type.Id,
                    StockQuantity = 20,
                    LowStockThreshold = 5,
                    IsOffer = cakeIndex % 5 == 0,
                    IsNewArrival = cakeIndex > 28,
                    PopularityScore = 55 + (cakeIndex % 40)
                });

                cakeIndex++;
            }
        }

        await context.SaveChangesAsync();

        var legacyCakes = await context.Cakes.Where(c => c.LowStockThreshold <= 0).ToListAsync();
        if (legacyCakes.Count > 0)
        {
            foreach (var cake in legacyCakes)
            {
                cake.LowStockThreshold = 5;
            }

            await context.SaveChangesAsync();
        }
    }

    private static async Task EnsureContactMessageColumnsAsync(ApplicationDbContext context)
    {
        if (!context.Database.IsSqlite())
        {
            return;
        }

        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();

        try
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            await using (var pragma = connection.CreateCommand())
            {
                pragma.CommandText = "PRAGMA table_info('ContactMessages');";
                await using var reader = await pragma.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    columns.Add(reader.GetString(1));
                }
            }

            if (!columns.Contains("AdminReply"))
            {
                await context.Database.ExecuteSqlRawAsync("ALTER TABLE ContactMessages ADD COLUMN AdminReply TEXT NOT NULL DEFAULT ''; ");
            }

            if (!columns.Contains("RepliedOn"))
            {
                await context.Database.ExecuteSqlRawAsync("ALTER TABLE ContactMessages ADD COLUMN RepliedOn TEXT NULL; ");
            }

            if (!columns.Contains("IsResolved"))
            {
                await context.Database.ExecuteSqlRawAsync("ALTER TABLE ContactMessages ADD COLUMN IsResolved INTEGER NOT NULL DEFAULT 0; ");
            }
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private static async Task EnsureAspNetUserColumnsAsync(ApplicationDbContext context)
    {
        if (!context.Database.IsSqlite())
        {
            return;
        }

        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();

        try
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            await using (var pragma = connection.CreateCommand())
            {
                pragma.CommandText = "PRAGMA table_info('AspNetUsers');";
                await using var reader = await pragma.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    columns.Add(reader.GetString(1));
                }
            }

            if (!columns.Contains("DateOfBirth"))
            {
                await context.Database.ExecuteSqlRawAsync("ALTER TABLE AspNetUsers ADD COLUMN DateOfBirth TEXT NULL; ");
            }

            if (!columns.Contains("SavedAddressesJson"))
            {
                await context.Database.ExecuteSqlRawAsync("ALTER TABLE AspNetUsers ADD COLUMN SavedAddressesJson TEXT NOT NULL DEFAULT '[]'; ");
            }

            if (!columns.Contains("NotificationPreferences"))
            {
                await context.Database.ExecuteSqlRawAsync("ALTER TABLE AspNetUsers ADD COLUMN NotificationPreferences TEXT NOT NULL DEFAULT 'All'; ");
            }
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private static async Task EnsureCartAndOrderItemColumnsAsync(ApplicationDbContext context)
    {
        if (!context.Database.IsSqlite())
        {
            return;
        }

        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();

        try
        {
            var cartColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var cartPragma = connection.CreateCommand())
            {
                cartPragma.CommandText = "PRAGMA table_info('CartItems');";
                await using var reader = await cartPragma.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    cartColumns.Add(reader.GetString(1));
                }
            }

            if (!cartColumns.Contains("CustomMessage"))
            {
                await context.Database.ExecuteSqlRawAsync("ALTER TABLE CartItems ADD COLUMN CustomMessage TEXT NOT NULL DEFAULT ''; ");
            }

            var orderItemColumns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            await using (var orderItemPragma = connection.CreateCommand())
            {
                orderItemPragma.CommandText = "PRAGMA table_info('OrderItems');";
                await using var reader = await orderItemPragma.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    orderItemColumns.Add(reader.GetString(1));
                }
            }

            if (!orderItemColumns.Contains("CustomMessage"))
            {
                await context.Database.ExecuteSqlRawAsync("ALTER TABLE OrderItems ADD COLUMN CustomMessage TEXT NOT NULL DEFAULT ''; ");
            }
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private static async Task EnsureReviewSchemaAsync(ApplicationDbContext context)
    {
        if (context.Database.IsSqlServer())
        {
            return;
        }

        if (!context.Database.IsSqlite())
        {
            return;
        }

        await context.Database.ExecuteSqlRawAsync(@"
            CREATE TABLE IF NOT EXISTS Reviews (
                ReviewId INTEGER PRIMARY KEY AUTOINCREMENT,
                CakeId INTEGER NOT NULL,
                UserId TEXT NOT NULL,
                Rating INTEGER NOT NULL CHECK (Rating >= 1 AND Rating <= 5),
                Comment TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                IsApproved INTEGER NOT NULL DEFAULT 0,
                FOREIGN KEY (CakeId) REFERENCES Cakes(Id) ON DELETE CASCADE,
                FOREIGN KEY (UserId) REFERENCES AspNetUsers(Id) ON DELETE CASCADE
            );
        ");

        await context.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_Reviews_CakeId_IsApproved_CreatedAt ON Reviews (CakeId, IsApproved, CreatedAt);");
        await context.Database.ExecuteSqlRawAsync("CREATE INDEX IF NOT EXISTS IX_Reviews_UserId_CreatedAt ON Reviews (UserId, CreatedAt);");
    }

    private static async Task EnsureCakeStockColumnsAsync(ApplicationDbContext context)
    {
        if (!context.Database.IsSqlite())
        {
            return;
        }

        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();

        try
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            await using (var pragma = connection.CreateCommand())
            {
                pragma.CommandText = "PRAGMA table_info('Cakes');";
                await using var reader = await pragma.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    columns.Add(reader.GetString(1));
                }
            }

            if (!columns.Contains("StockQuantity"))
            {
                await context.Database.ExecuteSqlRawAsync("ALTER TABLE Cakes ADD COLUMN StockQuantity INTEGER NOT NULL DEFAULT 0;");
            }

            if (!columns.Contains("LowStockThreshold"))
            {
                await context.Database.ExecuteSqlRawAsync("ALTER TABLE Cakes ADD COLUMN LowStockThreshold INTEGER NOT NULL DEFAULT 5;");
            }
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private static async Task EnsureOfferColumnsAsync(ApplicationDbContext context)
    {
        if (!context.Database.IsSqlite() && !context.Database.IsSqlServer())
        {
            return;
        }

        var connection = context.Database.GetDbConnection();
        await connection.OpenAsync();

        try
        {
            var columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (context.Database.IsSqlite())
            {
                await using var pragma = connection.CreateCommand();
                pragma.CommandText = "PRAGMA table_info('Offers');";
                await using var reader = await pragma.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    columns.Add(reader.GetString(1));
                }

                if (!columns.Contains("ApplicableType"))
                {
                    await context.Database.ExecuteSqlRawAsync("ALTER TABLE Offers ADD COLUMN ApplicableType TEXT NOT NULL DEFAULT 'All Cakes';");
                }
            }
            else if (context.Database.IsSqlServer())
            {
                await using var command = connection.CreateCommand();
                command.CommandText = @"
                    SELECT COLUMN_NAME
                    FROM INFORMATION_SCHEMA.COLUMNS
                    WHERE TABLE_NAME = 'Offers';";

                await using var reader = await command.ExecuteReaderAsync();
                while (await reader.ReadAsync())
                {
                    columns.Add(reader.GetString(0));
                }

                if (!columns.Contains("ApplicableType"))
                {
                    await context.Database.ExecuteSqlRawAsync(@"
                        ALTER TABLE [Offers]
                        ADD [ApplicableType] nvarchar(max) NOT NULL CONSTRAINT [DF_Offers_ApplicableType] DEFAULT N'All Cakes';");
                }
            }
        }
        finally
        {
            await connection.CloseAsync();
        }
    }

    private static async Task<List<ApplicationUser>> EnsureCustomerUsersAsync(UserManager<ApplicationUser> userManager)
    {
        var customerProfiles = new[]
        {
            new
            {
                Email = "riya.customer@sweetslicecake.com",
                FullName = "Riya Sharma",
                Address = "21 Rose Garden, Noida",
                DateOfBirth = new DateTime(1998, 4, 12),
                SavedAddressesJson = "[\"Home: 21 Rose Garden, Noida\", \"Office: Sector 62, Noida\"]"
            },
            new
            {
                Email = "arjun.customer@sweetslicecake.com",
                FullName = "Arjun Mehta",
                Address = "74 Lake View, Gurgaon",
                DateOfBirth = new DateTime(1996, 9, 4),
                SavedAddressesJson = "[\"Home: 74 Lake View, Gurgaon\", \"Parents: Janakpuri, Delhi\"]"
            },
            new
            {
                Email = "neha.customer@sweetslicecake.com",
                FullName = "Neha Verma",
                Address = "12 Coral Avenue, Pune",
                DateOfBirth = new DateTime(2000, 1, 28),
                SavedAddressesJson = "[\"Home: 12 Coral Avenue, Pune\", \"Studio: Baner, Pune\"]"
            }
        };

        var customers = new List<ApplicationUser>();

        foreach (var profile in customerProfiles)
        {
            var user = await userManager.FindByEmailAsync(profile.Email);
            if (user is null)
            {
                user = new ApplicationUser
                {
                    UserName = profile.Email,
                    Email = profile.Email,
                    FullName = profile.FullName,
                    Address = profile.Address,
                    DateOfBirth = profile.DateOfBirth,
                    SavedAddressesJson = profile.SavedAddressesJson,
                    NotificationPreferences = "Offers"
                };

                await userManager.CreateAsync(user, "Customer@123");
            }

            if (!await userManager.IsInRoleAsync(user, "Customer"))
            {
                await userManager.AddToRoleAsync(user, "Customer");
            }

            customers.Add(user);
        }

        return customers;
    }

    private static async Task SeedUserSideDataAsync(ApplicationDbContext context, IReadOnlyList<ApplicationUser> customers)
    {
        if (customers.Count == 0)
        {
            return;
        }

        var cakes = await context.Cakes
            .OrderBy(c => c.Id)
            .ToListAsync();

        if (cakes.Count < 6)
        {
            return;
        }

        var firstCakes = cakes.Take(12).ToList();

        if (!await context.WishlistItems.AnyAsync())
        {
            context.WishlistItems.AddRange(
                new WishlistItem { UserId = customers[0].Id, CakeId = cakes[0].Id },
                new WishlistItem { UserId = customers[0].Id, CakeId = cakes[3].Id },
                new WishlistItem { UserId = customers[1].Id, CakeId = cakes[1].Id },
                new WishlistItem { UserId = customers[1].Id, CakeId = cakes[4].Id },
                new WishlistItem { UserId = customers[2].Id, CakeId = cakes[2].Id },
                new WishlistItem { UserId = customers[2].Id, CakeId = cakes[5].Id }
            );
        }

        if (!await context.CartItems.AnyAsync() && firstCakes.Count > 8)
        {
            context.CartItems.AddRange(
                new CartItem
                {
                    UserId = customers[0].Id,
                    CakeId = firstCakes[6].Id,
                    Quantity = 1,
                    CustomMessage = "Happy Birthday Aarav"
                },
                new CartItem
                {
                    UserId = customers[1].Id,
                    CakeId = firstCakes[7].Id,
                    Quantity = 2,
                    CustomMessage = "Congrats Team!"
                },
                new CartItem
                {
                    UserId = customers[2].Id,
                    CakeId = firstCakes[8].Id,
                    Quantity = 1,
                    CustomMessage = "Welcome little one"
                }
            );
        }

        if (!await context.Orders.AnyAsync())
        {
            var order1Items = new List<OrderItem>
            {
                new() { CakeId = firstCakes[0].Id, CakeName = firstCakes[0].Name, UnitPrice = firstCakes[0].Price, Quantity = 1, CustomMessage = "Happy Anniversary" },
                new() { CakeId = firstCakes[1].Id, CakeName = firstCakes[1].Name, UnitPrice = firstCakes[1].Price, Quantity = 1, CustomMessage = "Love and sweetness" }
            };

            var order2Items = new List<OrderItem>
            {
                new() { CakeId = firstCakes[2].Id, CakeName = firstCakes[2].Name, UnitPrice = firstCakes[2].Price, Quantity = 2, CustomMessage = "Best Wishes" },
                new() { CakeId = firstCakes[3].Id, CakeName = firstCakes[3].Name, UnitPrice = firstCakes[3].Price, Quantity = 1, CustomMessage = "Celebration Time" }
            };

            var order3Items = new List<OrderItem>
            {
                new() { CakeId = firstCakes[4].Id, CakeName = firstCakes[4].Name, UnitPrice = firstCakes[4].Price, Quantity = 1, CustomMessage = "Congratulations" },
                new() { CakeId = firstCakes[5].Id, CakeName = firstCakes[5].Name, UnitPrice = firstCakes[5].Price, Quantity = 2, CustomMessage = "From all of us" }
            };

            context.Orders.AddRange(
                CreateOrder("SSC-20260320-1001", customers[0], "21 Rose Garden, Noida", "UPI", "Delivered", DateTime.UtcNow.AddDays(-7), 75m, order1Items),
                CreateOrder("SSC-20260320-1002", customers[1], "74 Lake View, Gurgaon", "Card", "Shipped", DateTime.UtcNow.AddDays(-4), 50m, order2Items),
                CreateOrder("SSC-20260320-1003", customers[2], "12 Coral Avenue, Pune", "Cash on Delivery", "Placed", DateTime.UtcNow.AddDays(-1), 0m, order3Items)
            );
        }

        var approvedReviewedCakeIds = await context.Reviews
            .AsNoTracking()
            .Where(r => r.IsApproved)
            .Select(r => r.CakeId)
            .Distinct()
            .ToListAsync();

        var approvedReviewedSet = approvedReviewedCakeIds.ToHashSet();
        var demoComments = new[]
        {
            "Excellent flavor and fresh cream. Perfect for celebrations.",
            "Loved the texture and sweetness balance.",
            "Beautiful presentation and great taste.",
            "Soft sponge and premium quality finish.",
            "Delivery was on time and cake tasted amazing."
        };

        var reviewsToAdd = new List<Review>();
        foreach (var cake in cakes)
        {
            if (approvedReviewedSet.Contains(cake.Id))
            {
                continue;
            }

            var userIndex = cake.Id % customers.Count;
            var rating = 3 + (cake.Id % 3);
            var comment = demoComments[cake.Id % demoComments.Length];

            reviewsToAdd.Add(new Review
            {
                CakeId = cake.Id,
                UserId = customers[userIndex].Id,
                Rating = rating,
                Comment = comment,
                CreatedAt = DateTime.UtcNow.AddDays(-((cake.Id % 18) + 1)),
                IsApproved = true
            });
        }

        if (!await context.Reviews.AnyAsync(r => !r.IsApproved) && cakes.Count > 0)
        {
            reviewsToAdd.Add(new Review
            {
                CakeId = cakes[0].Id,
                UserId = customers[0].Id,
                Rating = 3,
                Comment = "This review is pending moderation for demo purposes.",
                CreatedAt = DateTime.UtcNow.AddDays(-1),
                IsApproved = false
            });
        }

        if (reviewsToAdd.Count > 0)
        {
            context.Reviews.AddRange(reviewsToAdd);
        }

        if (cakes.Count > 0)
        {
            foreach (var cake in cakes)
            {
                cake.StockQuantity = 20;
                cake.LowStockThreshold = 5;
            }
        }

        await context.SaveChangesAsync();
    }

    private static Order CreateOrder(
        string orderNumber,
        ApplicationUser user,
        string shippingAddress,
        string paymentMethod,
        string status,
        DateTime orderedOn,
        decimal discountAmount,
        List<OrderItem> items)
    {
        var subtotal = items.Sum(i => i.UnitPrice * i.Quantity);
        var tax = Math.Round(subtotal * 0.05m, 2);

        return new Order
        {
            OrderNumber = orderNumber,
            UserId = user.Id,
            OrderedOn = orderedOn,
            ShippingAddress = shippingAddress,
            PaymentMethod = paymentMethod,
            Status = status,
            Subtotal = subtotal,
            Tax = tax,
            DiscountAmount = discountAmount,
            Total = subtotal + tax - discountAmount,
            Items = items
        };
    }
}
