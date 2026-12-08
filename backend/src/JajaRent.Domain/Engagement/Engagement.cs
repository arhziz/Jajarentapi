namespace JajaRent.Domain;

public sealed class Favorite
{
    public Guid ClientId { get; set; }
    public Guid PropertyId { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Inquiry : Entity
{
    public Guid ClientId { get; set; }
    public Guid PropertyId { get; set; }
    public string Message { get; set; } = "";
    public InquiryStatus Status { get; set; }
}

public sealed class Conversation : Entity
{
    public Guid InquiryId { get; set; }
    public Guid ClientId { get; set; }
    public Guid AdvertiserId { get; set; }

    public void RequireParticipant(Guid user)
    {
        if (user != ClientId && user != AdvertiserId)
            throw new RuleException("Not a participant.");
    }
}

public sealed class Message : Entity
{
    public Guid ConversationId { get; set; }
    public Guid SenderId { get; set; }
    public string Body { get; set; } = "";
    public DateTimeOffset? ReadAt { get; set; }
}

public sealed class Notification : Entity
{
    public Guid UserId { get; set; }
    public string Kind { get; set; } = "";
    public Guid TargetId { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
    public Guid OutboxId { get; set; }
    public DateTimeOffset? PushSentAt { get; set; }
    public DateTimeOffset NextPushAt { get; set; } = DateTimeOffset.UtcNow;
    public int PushAttempts { get; set; }
}

public sealed class Device : Entity
{
    public Guid UserId { get; set; }
    public string Token { get; set; } = "";
    public string TokenHash { get; set; } = "";
    public string Platform { get; set; } = "";
}

public sealed class Report : Entity
{
    public Guid UserId { get; set; }
    public Guid PropertyId { get; set; }
    public string Reason { get; set; } = "";
    public bool Resolved { get; set; }
    public string? Resolution { get; set; }
}

public sealed class AdminAuditLog : Entity
{
    public Guid ActorId { get; set; }
    public string Action { get; set; } = "";
    public Guid TargetId { get; set; }
    public string Reason { get; set; } = "";
}

public sealed class OutboxEvent : Entity
{
    public Guid UserId { get; set; }
    public string Kind { get; set; } = "";
    public Guid TargetId { get; set; }
    public DateTimeOffset? ProcessedAt { get; set; }
    public DateTimeOffset AvailableAt { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class WebhookReceipt : Entity
{
    public string Provider { get; set; } = "";
    public string EventKey { get; set; } = "";
    public string Reference { get; set; } = "";
    public DateTimeOffset? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset AvailableAt { get; set; } = DateTimeOffset.UtcNow;
}
