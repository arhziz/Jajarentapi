namespace JajaRent.Domain;

public sealed class UserProfile : Entity
{
    public Guid UserId { get; set; }
    public string DisplayName { get; set; } = "";
    public string? ContactEmail { get; set; }
    public string? ContactPhone { get; set; }
    public bool ShareEmail { get; set; }
    public bool SharePhone { get; set; }
}

public sealed class RefreshSession : Entity
{
    public Guid UserId { get; set; }
    public Guid FamilyId { get; set; }
    public string TokenHash { get; set; } = "";
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? RevokedAt { get; set; }
}

public sealed class KycVerification : Entity
{
    public Guid UserId { get; set; }
    public string Provider { get; set; } = "";
    public string ProviderReference { get; set; } = "";
    public KycStatus Status { get; set; }
    public string? ReviewReason { get; set; }
    public bool ProviderCompleted { get; set; }
}
