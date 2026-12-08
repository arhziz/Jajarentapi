using JajaRent.Domain;

namespace JajaRent.UnitTests;

public class DomainTests
{
    public static Property Valid() =>
        new()
        {
            OwnerId = Guid.NewGuid(),
            Title = "Apartment",
            Description = "Description",
            PropertyType = "Apartment",
            ListingType = ListingType.Sale,
            Price = 100,
            Currency = "NGN",
            Location = new()
            {
                Country = "NG",
                Region = "Lagos",
                City = "Ikeja",
                Coordinate = new(6.601234, 3.351234),
                StreetAddress = "Private street",
            },
        };

    [Fact]
    public void Listing_lifecycle_requires_review_and_preserves_data_when_closed()
    {
        var p = Valid();
        p.Submit();
        Assert.Equal(PropertyStatus.PendingReview, p.Status);
        Assert.Throws<RuleException>(p.EnsureEditable);
        p.Review(true, "approved");
        Assert.NotNull(p.PublishedAt);
        p.Close();
        Assert.Equal(PropertyStatus.Closed, p.Status);
        Assert.Equal("Private street", p.Location.StreetAddress);
        Assert.Throws<RuleException>(p.Submit);
    }

    [Fact]
    public void Rejected_listing_can_be_fixed_and_resubmitted()
    {
        var p = Valid();
        p.Submit();
        p.Review(false, "Fix description");
        p.EnsureEditable();
        p.Submit();
        Assert.Equal(PropertyStatus.PendingReview, p.Status);
        Assert.Null(p.ReviewReason);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void Nonpositive_price_is_rejected(decimal price)
    {
        var p = Valid();
        p.Price = price;
        Assert.Throws<RuleException>(p.Validate);
    }

    [Fact]
    public void Missing_coordinate_prevents_submission()
    {
        var p = Valid();
        p.Location.Coordinate = null;
        Assert.Throws<RuleException>(p.Submit);
    }

    [Fact]
    public void Rent_requires_period_and_cannot_be_promoted()
    {
        var p = Valid();
        p.ListingType = ListingType.Rent;
        Assert.Throws<RuleException>(p.Validate);
        p.RentPeriod = RentPeriod.Monthly;
        p.Submit();
        p.Review(true, "approved");
        Assert.Throws<RuleException>(p.EnsurePromotable);
    }

    [Theory]
    [InlineData(91, 0)]
    [InlineData(0, 181)]
    [InlineData(double.NaN, 0)]
    [InlineData(double.PositiveInfinity, 0)]
    public void Invalid_coordinates_rejected(double lat, double lng)
    {
        Assert.False(new Coordinate(lat, lng).IsValid);
    }

    [Fact]
    public void Location_is_coarsened_deterministically()
    {
        var c = new Coordinate(6.601234, 3.351234);
        Assert.Equal(new Coordinate(6.60, 3.35), c.Approximate());
    }

    [Fact]
    public void Nonparticipant_cannot_use_conversation()
    {
        var c = new Conversation { ClientId = Guid.NewGuid(), AdvertiserId = Guid.NewGuid() };
        c.RequireParticipant(c.ClientId);
        Assert.Throws<RuleException>(() => c.RequireParticipant(Guid.NewGuid()));
    }

    [Theory]
    [InlineData("wrong", 100, "NGN", "buyer@example.com", true)]
    [InlineData("ref", 99, "NGN", "buyer@example.com", true)]
    [InlineData("ref", 100, "USD", "buyer@example.com", true)]
    [InlineData("ref", 100, "NGN", "other@example.com", true)]
    [InlineData("ref", 100, "NGN", "buyer@example.com", false)]
    public void Payment_must_match_every_purchase_field(
        string reference,
        long amount,
        string currency,
        string email,
        bool success
    )
    {
        var p = new Payment
        {
            Reference = "ref",
            AmountMinor = 100,
            Currency = "NGN",
            CustomerEmail = "buyer@example.com",
        };
        Assert.Throws<RuleException>(() => p.Verify(reference, amount, currency, email, success));
        Assert.Equal(PaymentStatus.Pending, p.Status);
    }

    [Fact]
    public void Payment_accepts_authoritative_matching_success()
    {
        var p = new Payment
        {
            Reference = "ref",
            AmountMinor = 100,
            Currency = "NGN",
            CustomerEmail = "buyer@example.com",
        };
        p.Verify("ref", 100, "NGN", "BUYER@example.com", true);
        Assert.Equal(PaymentStatus.Succeeded, p.Status);
    }
}
