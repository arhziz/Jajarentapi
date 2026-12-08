using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using JajaRent.Domain;
using JajaRent.Infrastructure;

namespace JajaRent.UnitTests;

public class ProviderTests
{
    private static string Hex(byte[] b) => Convert.ToHexString(b).ToLowerInvariant();

    [Fact]
    public void Paystack_signature_checks_raw_body_timestamp_and_rejects_downgrade()
    {
        var options = new PaystackOptions
        {
            WebhookSecret = "whsec_test",
            SecretKey = "sk_test",
            AllowLegacyWebhook = true,
        };
        var gateway = new PaystackGateway(new HttpClient(), options);
        var body = Encoding.UTF8.GetBytes("{ \"event\": \"charge.success\" }");
        var t = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var signature = Hex(
            HMACSHA512.HashData(
                Encoding.UTF8.GetBytes(options.WebhookSecret),
                Encoding.UTF8.GetBytes(t + "." + Encoding.UTF8.GetString(body))
            )
        );
        var header = $"t={t},v1=whk_test:{signature}";
        Assert.True(gateway.ValidateWebhook(body, header, ""));
        Assert.False(gateway.ValidateWebhook(Encoding.UTF8.GetBytes("{}"), header, ""));
        Assert.False(
            gateway.ValidateWebhook(body, header.Replace(t.ToString(), (t - 600).ToString()), "")
        );
        var legacy = Hex(HMACSHA512.HashData(Encoding.UTF8.GetBytes(options.SecretKey), body));
        Assert.True(gateway.ValidateWebhook(body, "", legacy));
        Assert.False(gateway.ValidateWebhook(body, "invalid", legacy));
    }

    [Fact]
    public async Task Paystack_verification_reads_authoritative_response()
    {
        var handler = new StubHandler(
            """{"status":true,"data":{"reference":"jr_test","amount":12000,"currency":"NGN","status":"success","customer":{"email":"test@example.com"}}}"""
        );
        var gateway = new PaystackGateway(new HttpClient(handler), new() { SecretKey = "sk_test" });
        var result = await gateway.Verify("jr_test", default);
        Assert.True(result.Successful);
        Assert.Equal(12000, result.AmountMinor);
        Assert.Equal("https://api.paystack.co/transaction/verify/jr_test", handler.Url);
    }

    [Theory]
    [InlineData("Completed", true, true, KycStatus.Verified)]
    [InlineData("Completed", true, false, KycStatus.Failed)]
    [InlineData("Completed", false, true, KycStatus.Failed)]
    [InlineData("Pending", true, true, KycStatus.Pending)]
    [InlineData("Abandoned", true, true, KycStatus.Failed)]
    public void Dojah_checks_outcome_and_required_steps(
        string state,
        bool overall,
        bool step,
        KycStatus expected
    )
    {
        var provider = new DojahKycProvider(
            new() { WidgetId = "approved-flow", RequiredChecks = ["id"] }
        );
        var body = JsonSerializer.SerializeToUtf8Bytes(
            new
            {
                reference_id = "jr_reference",
                widget_id = "approved-flow",
                verification_status = state,
                status = overall,
                data = new { id = new { status = step } },
            }
        );
        Assert.Equal(expected, provider.ReadOutcome(body).Status);
    }

    [Fact]
    public void Dojah_completed_without_policy_requires_review()
    {
        var provider = new DojahKycProvider(new() { WidgetId = "flow" });
        var body = Encoding.UTF8.GetBytes(
            """{"reference_id":"ref","widget_id":"flow","verification_status":"Completed","status":true}"""
        );
        Assert.Equal(KycStatus.NeedsReview, provider.ReadOutcome(body).Status);
    }

    [Fact]
    public void Dojah_signature_requires_subscription_secret_and_exact_bytes()
    {
        var p = new DojahKycProvider(new() { WebhookSecret = "subscription" });
        var body = Encoding.UTF8.GetBytes("{}");
        var signature = Hex(HMACSHA256.HashData(Encoding.UTF8.GetBytes("subscription"), body));
        Assert.True(p.ValidateWebhook(body, signature));
        Assert.False(p.ValidateWebhook(Encoding.UTF8.GetBytes("{ }"), signature));
        Assert.False(p.ValidateWebhook(body, "not-hex"));
    }

    private sealed class StubHandler(string json) : HttpMessageHandler
    {
        public string? Url { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken ct
        )
        {
            Url = request.RequestUri!.ToString();
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            return Task.FromResult(
                new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(json, Encoding.UTF8, "application/json"),
                }
            );
        }
    }
}
