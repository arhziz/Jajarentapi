using JajaRent.Application;
using JajaRent.Domain;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using NetTopologySuite.Geometries;
using Coordinate = JajaRent.Domain.Coordinate;

namespace JajaRent.Infrastructure;

public sealed class AppUser : IdentityUser<Guid>
{
    public bool Suspended { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class AppRole : IdentityRole<Guid> { }

public sealed class AppDbContext(
    DbContextOptions<AppDbContext> options,
    IDataProtectionProvider protection
) : IdentityDbContext<AppUser, AppRole, Guid>(options)
{
    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema("jajarent");
        b.HasPostgresExtension("postgis");
        b.Entity<AppUser>().ToTable("Users");
        b.Entity<AppRole>().ToTable("Roles");
        b.Entity<IdentityUserRole<Guid>>().ToTable("UserRoles");
        b.Entity<AppUser>().HasIndex(u => u.PhoneNumber).IsUnique();
        b.Entity<AppUser>().HasIndex(u => u.NormalizedEmail).IsUnique();
        foreach (
            var t in typeof(Entity)
                .Assembly.GetTypes()
                .Where(t => t.IsClass && !t.IsAbstract && typeof(Entity).IsAssignableFrom(t))
        )
        {
            var e = b.Entity(t);
            e.HasKey(nameof(Entity.Id));
            e.Property(nameof(Entity.Version)).IsConcurrencyToken();
        }
        b.Entity<Property>()
            .HasOne(p => p.Location)
            .WithOne()
            .HasForeignKey<PropertyLocation>(l => l.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Property>()
            .OwnsOne(
                p => p.Inspection,
                settings =>
                {
                    settings.Property(s => s.Fee).HasPrecision(16, 2);
                    settings.Property(s => s.Rules).HasMaxLength(2000);
                }
            );
        b.Entity<InspectionBooking>().Property(b => b.RequestKey).HasMaxLength(100);
        b.Entity<InspectionBooking>().HasIndex(b => new { b.ClientId, b.RequestKey }).IsUnique();
        b.Entity<InspectionBooking>().HasIndex(b => new { b.PropertyId, b.ScheduledAt });
        b.Entity<InspectionBooking>().HasIndex(b => new { b.Status, b.ExpiresAt });
        b.Entity<InspectionCharge>()
            .HasOne<InspectionBooking>()
            .WithOne()
            .HasForeignKey<InspectionCharge>(p => p.BookingId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<InspectionCharge>().Property(p => p.Reference).HasMaxLength(100);
        b.Entity<InspectionCharge>().HasIndex(p => p.Reference).IsUnique();
        b.Entity<Property>().Navigation(p => p.Location).AutoInclude();
        b.Entity<Property>().Navigation(p => p.Images).AutoInclude();
        b.Entity<Property>().Navigation(p => p.Amenities).AutoInclude();
        b.Entity<Property>()
            .HasMany(p => p.Images)
            .WithOne()
            .HasForeignKey(i => i.PropertyId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Property>()
            .HasMany(p => p.Amenities)
            .WithOne()
            .HasForeignKey(a => a.PropertyId)
            .OnDelete(DeleteBehavior.Cascade);
        b.Entity<Property>().Property(p => p.Price).HasPrecision(20, 2);
        b.Entity<Property>().Property(p => p.AreaSquareMetres).HasPrecision(18, 2);
        b.Entity<Property>()
            .HasIndex(p => new
            {
                p.Status,
                p.ListingType,
                p.Price,
            });
        b.Entity<Property>().HasIndex(p => new { p.OwnerId, p.CreatedAt });
        b.Entity<Property>()
            .ToTable("Properties", t =>
            {
                t.HasCheckConstraint(
                    "CK_Property_Numbers",
                    "\"Price\" > 0 AND \"Bedrooms\" >= 0 AND \"Bathrooms\" >= 0 AND \"AreaSquareMetres\" >= 0"
                );
                t.HasCheckConstraint(
                    "CK_Property_RentPeriod",
                    "(\"ListingType\" = 1 AND \"RentPeriod\" IS NOT NULL) OR (\"ListingType\" = 0 AND \"RentPeriod\" IS NULL)"
                );
            });
        b.Entity<PropertyLocation>().HasKey(l => l.PropertyId);
        var coordinateConverter = new ValueConverter<Coordinate, Point>(
            c => new Point(c.Longitude, c.Latitude) { SRID = 4326 },
            p => new Coordinate(p.Y, p.X)
        );
        b.Entity<PropertyLocation>()
            .Property(l => l.Coordinate)
            .HasConversion(coordinateConverter)
            .HasColumnType("geography (point,4326)")
            .HasColumnName("Point");
        b.Entity<PropertyLocation>().HasIndex(l => l.Coordinate).HasMethod("gist");
        b.Entity<PropertyLocation>()
            .Property<Point>("PublicPoint")
            .HasColumnType("geography (point,4326)");
        b.Entity<PropertyLocation>().HasIndex("PublicPoint").HasMethod("gist");
        b.Entity<PropertyLocation>().Property<double?>("PublicLatitude");
        b.Entity<PropertyLocation>().Property<double?>("PublicLongitude");
        b.Entity<PropertyLocation>()
            .HasIndex(l => new
            {
                l.City,
                l.Region,
                l.Country,
            });
        b.Entity<PropertyLocation>()
            .ToTable("PropertyLocations", t =>
                t.HasCheckConstraint(
                    "CK_Location_Area",
                    "length(trim(\"Country\")) > 0 AND length(trim(\"Region\")) > 0 AND length(trim(\"City\")) > 0"
                )
            );
        var protector = protection.CreateProtector("JajaRent.PrivateAddress.v1");
        b.Entity<PropertyLocation>()
            .Property(l => l.StreetAddress)
            .HasConversion(
                s => s == null ? null : protector.Protect(s),
                s => s == null ? null : protector.Unprotect(s)
            );
        b.Entity<PropertyImage>().HasIndex(i => new { i.PropertyId, i.SortOrder }).IsUnique();
        b.Entity<PropertyImage>().HasIndex(i => i.StorageKey).IsUnique();
        b.Entity<PropertyAmenity>().HasKey(a => new { a.PropertyId, a.AmenityId });
        b.Entity<PropertyAmenity>()
            .HasOne<Amenity>()
            .WithMany()
            .HasForeignKey(a => a.AmenityId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Amenity>().HasIndex(a => a.Name).IsUnique();
        b.Entity<Favorite>().HasKey(f => new { f.ClientId, f.PropertyId });
        b.Entity<Inquiry>().HasIndex(i => new { i.PropertyId, i.CreatedAt });
        b.Entity<Conversation>().HasIndex(c => c.InquiryId).IsUnique();
        b.Entity<Conversation>().HasIndex(c => c.ClientId);
        b.Entity<Conversation>().HasIndex(c => c.AdvertiserId);
        b.Entity<Message>().HasIndex(m => new { m.ConversationId, m.CreatedAt });
        b.Entity<UserProfile>().HasIndex(p => p.UserId).IsUnique();
        b.Entity<RefreshSession>().Property(s => s.TokenHash).HasMaxLength(64);
        b.Entity<Payment>().Property(p => p.Reference).HasMaxLength(100);
        b.Entity<Payment>().Property(p => p.IdempotencyKey).HasMaxLength(100);
        b.Entity<RefreshSession>().HasIndex(s => s.TokenHash).IsUnique();
        b.Entity<RefreshSession>().Property(s => s.TokenHash).HasMaxLength(64);
        b.Entity<Payment>().Property(p => p.Reference).HasMaxLength(100);
        b.Entity<Payment>().Property(p => p.IdempotencyKey).HasMaxLength(100);
        b.Entity<RefreshSession>().HasIndex(s => s.FamilyId);
        b.Entity<KycVerification>()
            .HasIndex(k => new { k.Provider, k.ProviderReference })
            .IsUnique();
        b.Entity<KycVerification>().HasIndex(k => new { k.UserId, k.Status });
        b.Entity<Payment>().HasIndex(p => p.Reference).IsUnique();
        b.Entity<Payment>().HasIndex(p => new { p.UserId, p.IdempotencyKey }).IsUnique();
        b.Entity<PropertyPromotion>().HasIndex(p => p.PaymentId).IsUnique();
        b.Entity<PropertyPromotion>().HasIndex(p => new { p.PropertyId, p.EndsAt });
        b.Entity<PromotionPackage>()
            .ToTable("PromotionPackages", t =>
                t.HasCheckConstraint(
                    "CK_Package_Price",
                    "\"AmountMinor\" > 0 AND \"DurationDays\" > 0"
                )
            );
        b.Entity<Payment>()
            .ToTable("Payments", t =>
                t.HasCheckConstraint(
                    "CK_Payment_Price",
                    "\"AmountMinor\" > 0 AND \"DurationDays\" > 0"
                )
            );
        b.Entity<WebhookReceipt>().HasIndex(w => new { w.Provider, w.EventKey }).IsUnique();
        b.Entity<WebhookReceipt>().HasIndex(w => new { w.ProcessedAt, w.AvailableAt });
        b.Entity<OutboxEvent>().HasIndex(o => new { o.ProcessedAt, o.AvailableAt });
        b.Entity<Notification>().HasIndex(n => n.OutboxId).IsUnique();
        b.Entity<Notification>().HasIndex(n => new { n.UserId, n.CreatedAt });
        b.Entity<Device>().HasIndex(d => d.TokenHash).IsUnique();
        b.Entity<Device>().Property(d => d.TokenHash).HasMaxLength(64);
        var deviceProtector = protection.CreateProtector("JajaRent.Device.v1");
        b.Entity<Device>()
            .Property(d => d.Token)
            .HasConversion(s => deviceProtector.Protect(s), s => deviceProtector.Unprotect(s));
        b.Entity<UploadIntent>().HasIndex(u => u.StorageKey).IsUnique();
        // Explicit foreign keys preserve history; no cascading deletes of users, properties or payments.
        foreach (
            var t in b
                .Model.GetEntityTypes()
                .Where(t => t.ClrType.Assembly == typeof(Entity).Assembly)
                .ToList()
        )
        {
            foreach (
                var name in new[]
                {
                    "UserId",
                    "OwnerId",
                    "ClientId",
                    "SenderId",
                    "AdvertiserId",
                    "ActorId",
                }
            )
                if (t.FindProperty(name) != null)
                    b.Entity(t.ClrType)
                        .HasOne(typeof(AppUser))
                        .WithMany()
                        .HasForeignKey(name)
                        .OnDelete(DeleteBehavior.Restrict);
            if (
                !t.IsOwned()
                && t.ClrType != typeof(PropertyLocation)
                && t.ClrType != typeof(PropertyImage)
                && t.ClrType != typeof(PropertyAmenity)
                && t.FindProperty("PropertyId") != null
            )
                b.Entity(t.ClrType)
                    .HasOne(typeof(Property))
                    .WithMany()
                    .HasForeignKey("PropertyId")
                    .OnDelete(DeleteBehavior.Restrict);
        }
        b.Entity<Conversation>()
            .HasOne<Inquiry>()
            .WithMany()
            .HasForeignKey(c => c.InquiryId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Message>()
            .HasOne<Conversation>()
            .WithMany()
            .HasForeignKey(m => m.ConversationId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Payment>()
            .HasOne<PromotionPackage>()
            .WithMany()
            .HasForeignKey(p => p.PackageId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<PropertyPromotion>()
            .HasOne<Payment>()
            .WithMany()
            .HasForeignKey(p => p.PaymentId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<Notification>()
            .HasOne<OutboxEvent>()
            .WithMany()
            .HasForeignKey(n => n.OutboxId)
            .OnDelete(DeleteBehavior.Restrict);
        b.Entity<AppUser>().Property(u => u.PhoneNumber).HasMaxLength(16);
        b.Entity<AdminAuditLog>().HasIndex(a => new { a.TargetId, a.CreatedAt });
        b.Entity<Notification>().HasIndex(n => new { n.PushSentAt, n.NextPushAt });
        var lengths = new Dictionary<string, int>
        {
            { "Name", 100 },
            { "Title", 160 },
            { "Description", 10000 },
            { "PropertyType", 80 },
            { "Currency", 3 },
            { "Country", 80 },
            { "Region", 100 },
            { "City", 100 },
            { "Neighborhood", 150 },
            { "StorageKey", 512 },
            { "AltText", 300 },
            { "ContentType", 100 },
            { "TokenHash", 64 },
            { "Provider", 32 },
            { "ProviderReference", 100 },
            { "Reference", 100 },
            { "EventKey", 160 },
            { "Kind", 80 },
            { "Action", 80 },
            { "Reason", 1000 },
            { "ReviewReason", 1000 },
            { "Resolution", 1000 },
            { "Body", 4000 },
            { "Message", 4000 },
            { "DisplayName", 100 },
            { "CustomerEmail", 254 },
            { "ContactEmail", 254 },
            { "ContactPhone", 16 },
            { "CheckoutUrl", 2048 },
            { "IdempotencyKey", 100 },
            { "Platform", 20 },
        };
        foreach (var e in b.Model.GetEntityTypes())
        foreach (var p in e.GetProperties().Where(p => p.ClrType == typeof(string)))
            if (p.GetMaxLength() == null && p.GetValueConverter() == null)
                p.SetMaxLength(lengths.GetValueOrDefault(p.Name, 10000));
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        foreach (
            var entry in ChangeTracker
                .Entries<Entity>()
                .Where(e => e.State is EntityState.Added or EntityState.Modified)
        )
        {
            entry.Entity.UpdatedAt = DateTimeOffset.UtcNow;
            entry.Entity.Version = Guid.NewGuid();
        }
        foreach (
            var entry in ChangeTracker
                .Entries<PropertyLocation>()
                .Where(e => e.State is EntityState.Added or EntityState.Modified)
        )
        {
            var c = entry.Entity.DiscloseExactAddress
                ? entry.Entity.Coordinate
                : entry.Entity.Coordinate?.Approximate();
            entry.Property("PublicPoint").CurrentValue = c.HasValue
                ? new Point(c.Value.Longitude, c.Value.Latitude) { SRID = 4326 }
                : null;
            entry.Property("PublicLatitude").CurrentValue = c?.Latitude;
            entry.Property("PublicLongitude").CurrentValue = c?.Longitude;
        }
        return base.SaveChangesAsync(ct);
    }
}
