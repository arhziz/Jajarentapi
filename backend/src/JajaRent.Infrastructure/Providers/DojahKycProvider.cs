using System.Text.Json;
using JajaRent.Application;
using JajaRent.Domain;

namespace JajaRent.Infrastructure;

public sealed class DojahOptions
{
    public string Mode { get; set; } = "Disabled";
    public string AppId { get; set; } = "";
    public string PublicKey { get; set; } = "";
    public string SecretKey { get; set; } = "";
    public string WidgetId { get; set; } = "";
    public string WebhookSecret { get; set; } = "";
    public string[] RequiredChecks { get; set; } = [];
    public string SenderId { get; set; } = "";
}

public sealed class DojahKycProvider(DojahOptions options) : IKycProvider
{
    public string Name => "dojah";

    public KycSessionDto CreateSession(string reference)
    {
        if (
            options.Mode != "Dojah"
            || string.IsNullOrWhiteSpace(options.WidgetId)
            || string.IsNullOrWhiteSpace(options.AppId)
            || string.IsNullOrWhiteSpace(options.PublicKey)
        )
            throw new ApiException(503, "Dojah is not configured.");
        return new(Name, reference, options.AppId, options.PublicKey, options.WidgetId);
    }

    public bool ValidateWebhook(byte[] body, string signature) =>
        Signatures.Hmac256(body, options.WebhookSecret, signature);

    public KycOutcome ReadOutcome(byte[] body)
    {
        using var json = JsonDocument.Parse(body);
        var r = json.RootElement;
        var reference = r.GetProperty("reference_id").GetString()
            ?? throw new ApiException(400, "Missing reference.");
        if (
            !r.TryGetProperty("widget_id", out var widget)
            || widget.GetString() != options.WidgetId
        )
            throw new ApiException(400, "Unexpected verification flow.");
        var state = r.GetProperty("verification_status").GetString();
        if (state is "Ongoing" or "Pending")
            return new(reference, KycStatus.Pending, false);
        if (state is "Failed" or "Abandoned")
            return new(reference, KycStatus.Failed, true);
        if (state != "Completed")
            throw new ApiException(400, "Unknown verification status.");
        if (!r.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.True)
            return new(reference, KycStatus.Failed, true);
        // Completion alone never means verified. Unapproved/missing check policy requires human review.
        if (options.RequiredChecks.Length == 0)
            return new(reference, KycStatus.NeedsReview, true);
        if (!r.TryGetProperty("data", out var data))
            return new(reference, KycStatus.NeedsReview, true);
        foreach (var check in options.RequiredChecks)
        {
            if (
                !data.TryGetProperty(check, out var step)
                || !step.TryGetProperty("status", out var passed)
            )
                return new(reference, KycStatus.NeedsReview, true);
            if (passed.ValueKind != JsonValueKind.True)
                return new(reference, KycStatus.Failed, true);
        }
        return new(reference, KycStatus.Verified, true);
    }
}

public sealed class DevelopmentKycProvider : IKycProvider
{
    public string Name => "development-mock";

    public KycSessionDto CreateSession(string reference) => new(Name, reference, null, null, null);

    public bool ValidateWebhook(byte[] body, string signature) => false;

    public KycOutcome ReadOutcome(byte[] body) =>
        throw new ApiException(400, "Development KYC is reviewed through the admin endpoint.");
}
