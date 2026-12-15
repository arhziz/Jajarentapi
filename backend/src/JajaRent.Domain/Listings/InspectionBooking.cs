namespace JajaRent.Domain;

public enum BookingStatus
{
    PendingAdvertiser,
    AwaitingPayment,
    Confirmed,
    Declined,
    Expired,
    PaymentReview,
}

public sealed class InspectionBooking : Entity
{
    public Guid PropertyId { get; set; }
    public Guid ClientId { get; set; }
    public Guid AdvertiserId { get; set; }
    public DateTimeOffset ScheduledAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public BookingStatus Status { get; set; }
    public long AmountMinor { get; set; }
    public string Currency { get; set; } = "";
    public string Rules { get; set; } = "";
    public string RequestKey { get; set; } = "";
}

public sealed class InspectionCharge : Entity, ICheckoutCharge
{
    public Guid BookingId { get; set; }
    public string Reference { get; set; } = "";
    public long AmountMinor { get; set; }
    public string Currency { get; set; } = "";
    public string CustomerEmail { get; set; } = "";
    public string? CheckoutUrl { get; set; }
    public DateTimeOffset? VerifiedAt { get; set; }
}

public interface ICheckoutCharge
{
    string Reference { get; }
    long AmountMinor { get; }
    string Currency { get; }
    string CustomerEmail { get; }
}
