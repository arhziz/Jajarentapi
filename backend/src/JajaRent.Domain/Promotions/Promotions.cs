namespace JajaRent.Domain;

public sealed class PromotionPackage : Entity
{
    public string Name { get; set; } = "";
    public PromotionKind Kind { get; set; }
    public long AmountMinor { get; set; }
    public string Currency { get; set; } = "";
    public int DurationDays { get; set; }
    public bool Active { get; set; }
}

public sealed class Payment : Entity, ICheckoutCharge
{
    public Guid UserId { get; set; }
    public Guid PropertyId { get; set; }
    public Guid PackageId { get; set; }
    public string Reference { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public long AmountMinor { get; set; }
    public string Currency { get; set; } = "";
    public int DurationDays { get; set; }
    public PromotionKind Kind { get; set; }
    public string CustomerEmail { get; set; } = "";
    public string? CheckoutUrl { get; set; }
    public PaymentStatus Status { get; private set; }

    public void Verify(
        string reference,
        long amount,
        string currency,
        string email,
        bool successful
    )
    {
        if (
            !successful
            || reference != Reference
            || amount != AmountMinor
            || currency != Currency
            || !string.Equals(email, CustomerEmail, StringComparison.OrdinalIgnoreCase)
        )
            throw new RuleException("Payment verification did not match the purchase.");
        Status = PaymentStatus.Succeeded;
    }
}

public sealed class PropertyPromotion : Entity
{
    public Guid PropertyId { get; set; }
    public Guid PaymentId { get; set; }
    public PromotionKind Kind { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public bool ExpiryNotified { get; set; }
}
