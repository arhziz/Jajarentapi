using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JajaRent.Application;
using JajaRent.Domain;

namespace JajaRent.Infrastructure;

public sealed class PaystackOptions
{
    public string SecretKey { get; set; } = "";
    public string WebhookSecret { get; set; } = "";
    public bool AllowLegacyWebhook { get; set; }
    public string CallbackUrl { get; set; } = "";
}

public static class Signatures
{
    public static bool EqualHex(byte[] expected, string actual)
    {
        try
        {
            return CryptographicOperations.FixedTimeEquals(expected, Convert.FromHexString(actual));
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public static bool Hmac256(byte[] body, string secret, string signature) =>
        secret.Length > 0
        && EqualHex(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), body), signature);
}

public sealed class PaystackGateway(HttpClient http, PaystackOptions options) : IPaymentGateway
{
    private HttpRequestMessage Request(HttpMethod method, string path)
    {
        if (string.IsNullOrWhiteSpace(options.SecretKey))
            throw new ApiException(503, "Paystack is not configured.");
        var request = new HttpRequestMessage(method, "https://api.paystack.co/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.SecretKey);
        return request;
    }

    public async Task<string> Initialize(ICheckoutCharge payment, CancellationToken ct)
    {
        using var request = Request(HttpMethod.Post, "transaction/initialize");
        request.Content = JsonContent.Create(
            new
            {
                email = payment.CustomerEmail,
                amount = payment.AmountMinor,
                currency = payment.Currency,
                reference = payment.Reference,
                callback_url = options.CallbackUrl,
            }
        );
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new ApiException(
                502,
                "Payment provider could not initialize checkout; use the persisted reference to reconcile."
            );
        using var json = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct),
            cancellationToken: ct
        );
        if (!json.RootElement.GetProperty("status").GetBoolean())
            throw new ApiException(502, "Payment initialization was declined.");
        return json.RootElement.GetProperty("data").GetProperty("authorization_url").GetString()
            ?? throw new ApiException(502, "Payment checkout URL was not returned.");
    }

    public async Task<VerifiedPayment> Verify(string reference, CancellationToken ct)
    {
        using var request = Request(
            HttpMethod.Get,
            "transaction/verify/" + Uri.EscapeDataString(reference)
        );
        using var response = await http.SendAsync(request, ct);
        if (!response.IsSuccessStatusCode)
            throw new ApiException(502, "Payment verification is temporarily unavailable.");
        using var json = await JsonDocument.ParseAsync(
            await response.Content.ReadAsStreamAsync(ct),
            cancellationToken: ct
        );
        var root = json.RootElement;
        if (!root.GetProperty("status").GetBoolean())
            throw new ApiException(502, "Payment verification failed.");
        var d = root.GetProperty("data");
        return new(
            d.GetProperty("reference").GetString()!,
            d.GetProperty("amount").GetInt64(),
            d.GetProperty("currency").GetString()!,
            d.GetProperty("customer").GetProperty("email").GetString()!,
            d.GetProperty("status").GetString() == "success"
        );
    }

    public bool ValidateWebhook(byte[] body, string signature, string legacySignature)
    {
        if (!string.IsNullOrEmpty(signature))
        {
            if (options.WebhookSecret.Length == 0)
                return false;
            var fields = signature
                .Split(',')
                .Select(x => x.Trim().Split('=', 2))
                .Where(x => x.Length == 2)
                .ToList();
            var timestamps = fields.Where(x => x[0] == "t").ToList();
            if (
                timestamps.Count != 1
                || !long.TryParse(timestamps[0][1], out var timestamp)
                || timestamp < DateTimeOffset.UtcNow.ToUnixTimeSeconds() - 300
                || timestamp > DateTimeOffset.UtcNow.ToUnixTimeSeconds() + 300
            )
                return false;
            var prefix = Encoding.UTF8.GetBytes(timestamp + ".");
            var payload = new byte[prefix.Length + body.Length];
            prefix.CopyTo(payload, 0);
            body.CopyTo(payload, prefix.Length);
            var expected = HMACSHA512.HashData(
                Encoding.UTF8.GetBytes(options.WebhookSecret),
                payload
            );
            return fields
                .Where(x => x[0] == "v1")
                .Select(x => x[1].Split(':', 2))
                .Any(x => x.Length == 2 && Signatures.EqualHex(expected, x[1]));
        }
        return options.AllowLegacyWebhook
            && options.SecretKey.Length > 0
            && Signatures.EqualHex(
                HMACSHA512.HashData(Encoding.UTF8.GetBytes(options.SecretKey), body),
                legacySignature
            );
    }
}
