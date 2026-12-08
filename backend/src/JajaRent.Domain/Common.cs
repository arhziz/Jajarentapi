namespace JajaRent.Domain;

public abstract class Entity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;
    public Guid Version { get; set; } = Guid.NewGuid();
}

public sealed class RuleException(string message) : Exception(message);

public static class Roles
{
    public static readonly string[] Public = ["Tenant", "Buyer", "Landlord", "Seller", "Agent"];
    public static readonly string[] Advertisers = ["Landlord", "Seller", "Agent"];
    public const string Admin = "Admin";
}

public enum ListingType
{
    Sale,
    Rent,
}

public enum PropertyStatus
{
    Draft,
    PendingReview,
    Published,
    Rejected,
    Closed,
}

public enum RentPeriod
{
    Monthly,
    Yearly,
}

public enum ReviewStatus
{
    Pending,
    Approved,
    Rejected,
}

public enum KycStatus
{
    Pending,
    Verified,
    Failed,
    NeedsReview,
}

public enum InquiryStatus
{
    New,
    Replied,
    Closed,
}

public enum PaymentStatus
{
    Pending,
    Succeeded,
}

public enum PromotionKind
{
    Featured,
    Premium,
}

public readonly record struct Coordinate(double Latitude, double Longitude)
{
    public bool IsValid =>
        double.IsFinite(Latitude)
        && double.IsFinite(Longitude)
        && Latitude is >= -90 and <= 90
        && Longitude is >= -180 and <= 180;

    public Coordinate Approximate() => new(Math.Round(Latitude, 2), Math.Round(Longitude, 2));
}
