namespace JajaRent.Domain;

public sealed class Property : Entity
{
    public Guid OwnerId { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public string PropertyType { get; set; } = "";
    public ListingType ListingType { get; set; }
    public decimal Price { get; set; }
    public string Currency { get; set; } = "";
    public RentPeriod? RentPeriod { get; set; }
    public int Bedrooms { get; set; }
    public int Bathrooms { get; set; }
    public decimal AreaSquareMetres { get; set; }
    public PropertyStatus Status { get; private set; } = PropertyStatus.Draft;
    public DateTimeOffset? PublishedAt { get; private set; }
    public string? ReviewReason { get; private set; }
    public InspectionSettings? Inspection { get; set; }
    public bool InspectionAvailable => Inspection is not null;
    public PropertyLocation Location { get; set; } = new();
    public List<PropertyImage> Images { get; set; } = [];
    public List<PropertyAmenity> Amenities { get; set; } = [];

    public void EnsureEditable()
    {
        if (Status is not (PropertyStatus.Draft or PropertyStatus.Rejected))
            throw new RuleException("Only draft or rejected properties can be edited.");
    }

    public void Validate()
    {
        if (
            string.IsNullOrWhiteSpace(Title)
            || string.IsNullOrWhiteSpace(Description)
            || string.IsNullOrWhiteSpace(PropertyType)
        )
            throw new RuleException("Title, description and property type are required.");
        if (Price <= 0 || Bedrooms < 0 || Bathrooms < 0 || AreaSquareMetres < 0)
            throw new RuleException(
                "Price must be positive; room counts and area cannot be negative."
            );
        if (Currency.Length != 3 || Currency.Any(c => c is < 'A' or > 'Z'))
            throw new RuleException("Currency must be an ISO 4217 code.");
        if (
            !Enum.IsDefined(ListingType)
            || (RentPeriod.HasValue && !Enum.IsDefined(RentPeriod.Value))
        )
            throw new RuleException("Invalid listing type or rent period.");
        if (ListingType == ListingType.Rent && RentPeriod == null)
            throw new RuleException("Rental listings require a rent period.");
        if (ListingType == ListingType.Sale && RentPeriod != null)
            throw new RuleException("Sale listings cannot specify a rent period.");
        if (
            string.IsNullOrWhiteSpace(Location.Country)
            || string.IsNullOrWhiteSpace(Location.Region)
            || string.IsNullOrWhiteSpace(Location.City)
        )
            throw new RuleException("Country, region and city are required.");
        if (Location.Coordinate is { IsValid: false })
            throw new RuleException("Invalid location coordinate.");
    }

    public void Submit()
    {
        EnsureEditable();
        Validate();
        if (Location.Coordinate is not { IsValid: true })
            throw new RuleException("A valid location is required before submission.");
        Status = PropertyStatus.PendingReview;
        ReviewReason = null;
    }

    public void Review(bool approved, string reason)
    {
        if (Status != PropertyStatus.PendingReview)
            throw new RuleException("Only pending submissions can be reviewed.");
        if (string.IsNullOrWhiteSpace(reason))
            throw new RuleException("A review reason is required.");
        Status = approved ? PropertyStatus.Published : PropertyStatus.Rejected;
        ReviewReason = reason;
        if (approved)
            PublishedAt = DateTimeOffset.UtcNow;
    }

    public void Close()
    {
        if (Status == PropertyStatus.Closed)
            return;
        Status = PropertyStatus.Closed;
    }

    public void EnsurePromotable()
    {
        if (ListingType != ListingType.Sale || Status != PropertyStatus.Published)
            throw new RuleException(
                "Only published sale listings can purchase a featured or premium package. Basic listings are free."
            );
    }
}

public sealed class InspectionSettings
{
    public decimal Fee { get; set; }
    public string Currency { get; set; } = "NGN";
    public string Rules { get; set; } = "";
}

public sealed class PropertyLocation
{
    public Guid PropertyId { get; set; }
    public string Country { get; set; } = "";
    public string Region { get; set; } = "";
    public string City { get; set; } = "";
    public string Neighborhood { get; set; } = "";
    public string? StreetAddress { get; set; }
    public Coordinate? Coordinate { get; set; }
    public bool DiscloseExactAddress { get; set; }
}

public sealed class PropertyImage : Entity
{
    public Guid PropertyId { get; set; }
    public string StorageKey { get; set; } = "";
    public int SortOrder { get; set; }
    public string AltText { get; set; } = "";
}

public sealed class Amenity : Entity
{
    public string Name { get; set; } = "";
}

public sealed class PropertyAmenity
{
    public Guid PropertyId { get; set; }
    public Guid AmenityId { get; set; }
}

public sealed class PropertyDocument : Entity
{
    public Guid PropertyId { get; set; }
    public string StorageKey { get; set; } = "";
    public string ContentType { get; set; } = "";
    public ReviewStatus Status { get; set; }
    public string? ReviewReason { get; set; }
}

public sealed class UploadIntent : Entity
{
    public Guid PropertyId { get; set; }
    public Guid OwnerId { get; set; }
    public string StorageKey { get; set; } = "";
    public string ContentType { get; set; } = "";
    public long Size { get; set; }
    public bool IsDocument { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public Guid? CompletedId { get; set; }
}
