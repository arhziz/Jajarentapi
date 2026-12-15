using System.ComponentModel.DataAnnotations;
using JajaRent.Domain;

namespace JajaRent.Application;

public class PageRequest
{
    [Range(1, 100000)]
    public int PageNumber { get; set; } = 1;

    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
    public int Skip => (PageNumber - 1) * PageSize;
}

public record Page<T>(IReadOnlyList<T> Items, int Total, int PageNumber, int PageSize);

public record RegisterRequest(
    [Required, EmailAddress, MaxLength(254)] string Email,
    [Required, MinLength(12), MaxLength(128)] string Password,
    [Required, MaxLength(100)] string DisplayName,
    [RegularExpression(@"^\+[1-9]\d{7,14}$")] string? Phone,
    [Required, MinLength(1), MaxLength(5)] string[] Roles
);

public record LoginRequest(
    [Required, MaxLength(254)] string Identifier,
    [Required, MaxLength(128)] string Password
);

public record RefreshRequest([Required, MaxLength(256)] string RefreshToken);

public record ForgotRequest([Required, MaxLength(254)] string Identifier);

public record ResetPasswordRequest(
    [Required] string Identifier,
    [Required, MaxLength(4096)] string Token,
    [Required, MinLength(12), MaxLength(128)] string Password
);

public record VerificationStartRequest(
    [Required, RegularExpression("^(email|phone)$")] string Channel
);

public record VerificationRequest(
    [Required, RegularExpression("^(email|phone)$")] string Channel,
    [Required, MaxLength(4096)] string Token
);

public record UserDto(
    Guid Id,
    string Email,
    string? Phone,
    bool EmailVerified,
    bool PhoneVerified,
    bool Suspended,
    IReadOnlyList<string> Roles
);

public record TokenPair(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt);

public record ProfileDto(
    Guid Id,
    string DisplayName,
    string? ContactEmail,
    string? ContactPhone,
    bool ShareEmail,
    bool SharePhone
);

public record ProfileRequest(
    [Required, MaxLength(100)] string DisplayName,
    [EmailAddress, MaxLength(254)] string? ContactEmail,
    [RegularExpression(@"^\+[1-9]\d{7,14}$")] string? ContactPhone,
    bool ShareEmail,
    bool SharePhone
);

public record LocationInput(
    [Required, MaxLength(80)] string Country,
    [Required, MaxLength(100)] string Region,
    [Required, MaxLength(100)] string City,
    [MaxLength(150)] string Neighborhood,
    [MaxLength(500)] string? StreetAddress,
    [Range(-90, 90)] double? Latitude,
    [Range(-180, 180)] double? Longitude,
    bool DiscloseExactAddress
);

public record PropertyRequest(
    [Required, MaxLength(160)] string Title,
    [Required, MaxLength(10000)] string Description,
    [Required, MaxLength(80)] string PropertyType,
    ListingType ListingType,
    [Range(typeof(decimal), "0.01", "999999999999999")] decimal Price,
    [Required, RegularExpression("^[A-Z]{3}$")] string Currency,
    RentPeriod? RentPeriod,
    [Range(0, 1000)] int Bedrooms,
    [Range(0, 1000)] int Bathrooms,
    [Range(typeof(decimal), "0", "999999999")] decimal AreaSquareMetres,
    [Required] LocationInput Location,
    [Required, MaxLength(100)] Guid[] AmenityIds,
    InspectionSettings? Inspection = null
);

public record ImageDto(Guid Id, string Url, int SortOrder, string AltText);

public record LocationDto(
    string Country,
    string Region,
    string City,
    string Neighborhood,
    string? StreetAddress,
    Coordinate? MapPoint,
    bool Approximate
);

public record PropertyDto(
    Guid Id,
    Guid? OwnerId,
    string Title,
    string Description,
    string PropertyType,
    ListingType ListingType,
    decimal Price,
    string Currency,
    RentPeriod? RentPeriod,
    int Bedrooms,
    int Bathrooms,
    decimal AreaSquareMetres,
    PropertyStatus Status,
    DateTimeOffset? PublishedAt,
    LocationDto Location,
    IReadOnlyList<ImageDto> Images,
    IReadOnlyList<Guid> AmenityIds,
    Guid Version,
    string? ReviewReason,
    InspectionSettings? Inspection = null
)
{
    public bool InspectionAvailable => Inspection != null;
}

public class SearchRequest : PageRequest, IValidatableObject
{
    public ListingType? ListingType { get; set; }

    [MaxLength(100)]
    public string? City { get; set; }

    [MaxLength(100)]
    public string? Region { get; set; }

    [MaxLength(150)]
    public string? Neighborhood { get; set; }

    [MaxLength(80)]
    public string? PropertyType { get; set; }

    [Range(typeof(decimal), "0", "999999999999999")]
    public decimal? MinPrice { get; set; }

    [Range(typeof(decimal), "0", "999999999999999")]
    public decimal? MaxPrice { get; set; }

    [RegularExpression("^[A-Z]{3}$")]
    public string? Currency { get; set; }

    [Range(0, 1000)]
    public int? Bedrooms { get; set; }

    [Range(0, 1000)]
    public int? Bathrooms { get; set; }

    [Range(typeof(decimal), "0", "999999999")]
    public decimal? MinArea { get; set; }

    [Range(typeof(decimal), "0", "999999999")]
    public decimal? MaxArea { get; set; }

    [MaxLength(100)]
    public Guid[] AmenityIds { get; set; } = [];

    [RegularExpression("^(newest|price_asc|price_desc)$")]
    public string Sort { get; set; } = "newest";

    [Range(-90, 90)]
    public double? Latitude { get; set; }

    [Range(-180, 180)]
    public double? Longitude { get; set; }

    [Range(0.1, 100)]
    public double? RadiusKm { get; set; }

    [Range(-90, 90)]
    public double? South { get; set; }

    [Range(-90, 90)]
    public double? North { get; set; }

    [Range(-180, 180)]
    public double? West { get; set; }

    [Range(-180, 180)]
    public double? East { get; set; }
    public bool Featured { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        var near = new[] { Latitude, Longitude, RadiusKm };
        var bounds = new[] { South, North, West, East };
        if (near.Any(x => x.HasValue) && near.Any(x => !x.HasValue))
            yield return new("Latitude, longitude and radiusKm must be supplied together.");
        if (
            bounds.Any(x => x.HasValue)
            && (bounds.Any(x => !x.HasValue) || South >= North || West >= East)
        )
            yield return new(
                "A complete, ordered bounding box is required; split boxes crossing the antimeridian."
            );
        if (MinPrice > MaxPrice || MinArea > MaxArea)
            yield return new("Minimum values cannot exceed maximums.");
        if (
            (MinPrice.HasValue || MaxPrice.HasValue || Sort.StartsWith("price"))
            && Currency == null
        )
            yield return new("Currency is required for price filtering or sorting.");
    }
}

public record TextRequest([Required, MaxLength(4000)] string Message);

public record ReviewRequest(bool Approved, [Required, MaxLength(1000)] string Reason);

public record ReasonRequest([Required, MaxLength(1000)] string Reason);

public record SuspendRequest(bool Suspended, [Required, MaxLength(1000)] string Reason);

public record UploadRequest(
    [Required, MaxLength(100)] string ContentType,
    [Range(1, 20971520)] long Size
);

public record UploadDto(Guid UploadId, string Url, DateTimeOffset ExpiresAt, string ContentType);

public record UploadCompleteRequest(
    Guid UploadId,
    [Range(0, 10000)] int SortOrder,
    [MaxLength(300)] string AltText
);

public record ImageOrderRequest([Required, MaxLength(100)] Guid[] ImageIds);

public record DeviceRequest(
    [Required, MaxLength(4096)] string InstallationId,
    [Required, RegularExpression("^(ios|android|web)$")] string Platform
);

public record KycSessionDto(
    string Provider,
    string Reference,
    string? AppId,
    string? PublicKey,
    string? WidgetId
);

public record KycDto(
    Guid Id,
    Guid UserId,
    string Provider,
    KycStatus Status,
    DateTimeOffset UpdatedAt
);

public record PackageRequest(
    [Required, MaxLength(100)] string Name,
    PromotionKind Kind,
    [Range(1, long.MaxValue)] long AmountMinor,
    [Required, RegularExpression("^[A-Z]{3}$")] string Currency,
    [Range(1, 366)] int DurationDays,
    bool Active
);

public record PackageDto(
    Guid Id,
    string Name,
    PromotionKind Kind,
    long AmountMinor,
    string Currency,
    int DurationDays,
    bool Active
);

public record CheckoutRequest(Guid PackageId);

public record PaymentDto(
    string Reference,
    Guid UserId,
    Guid PropertyId,
    Guid PackageId,
    long AmountMinor,
    string Currency,
    PaymentStatus Status,
    string? CheckoutUrl,
    DateTimeOffset CreatedAt
);

public record PromotionDto(
    Guid Id,
    Guid PropertyId,
    PromotionKind Kind,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt
);

public record InquiryDto(
    Guid Id,
    Guid PropertyId,
    Guid ClientId,
    string Message,
    InquiryStatus Status,
    DateTimeOffset CreatedAt
);

public record ConversationDto(Guid Id, Guid InquiryId, Guid ClientId, Guid AdvertiserId);

public record MessageDto(
    Guid Id,
    Guid SenderId,
    string Body,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt
);

public record NotificationDto(
    Guid Id,
    string Kind,
    Guid TargetId,
    DateTimeOffset CreatedAt,
    DateTimeOffset? ReadAt
);

public record DocumentDto(
    Guid Id,
    Guid PropertyId,
    ReviewStatus Status,
    string? ReviewReason,
    DateTimeOffset CreatedAt
);

public record ReportDto(
    Guid Id,
    Guid PropertyId,
    Guid UserId,
    string Reason,
    bool Resolved,
    string? Resolution
);

public record ContactDto(string DisplayName, string? Email, string? Phone);

public record DashboardDto(int Drafts, int Pending, int Published, int Closed, int Enquiries);

public record LookupDto(Guid Id, string Name);

public record HomeDto(
    IReadOnlyList<string> Categories,
    Page<PropertyDto> Featured,
    Page<PropertyDto> Recent
);
