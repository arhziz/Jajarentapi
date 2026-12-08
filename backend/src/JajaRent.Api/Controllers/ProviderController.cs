using JajaRent.Application;
using JajaRent.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JajaRent.Api.Controllers;

public sealed class ProviderController(KycService kyc, PaymentService payments) : ApiControllerBase
{
    [HttpPost("kyc/sessions"), Authorize(Policy = "Advertiser"), EnableRateLimiting("auth")]
    public Task<KycSessionDto> KycSession(CancellationToken ct) => kyc.Start(ct);

    [HttpGet("kyc/status")]
    public Task<Page<KycDto>> KycStatus([FromQuery] PageRequest page, CancellationToken ct) =>
        kyc.Status(page, ct);

    [HttpPost("kyc/webhooks/dojah"), AllowAnonymous, RequestSizeLimit(1048576)]
    [ProducesResponseType(200)]
    public async Task<IActionResult> Dojah(CancellationToken ct)
    {
        await kyc.Receive(await Raw(ct), Request.Headers["x-dojah-signature"].ToString(), ct);
        return Ok();
    }

    [HttpGet("promotions/packages"), AllowAnonymous]
    public Task<List<PackageDto>> Packages(
        [FromQuery] ListingType listingType,
        CancellationToken ct
    ) => payments.Packages(listingType, ct);

    [HttpGet("payments/{reference}")]
    public Task<PaymentDto> Payment(string reference, CancellationToken ct) =>
        payments.Get(reference, ct);

    [HttpPost("payments/{reference}/verify"), EnableRateLimiting("contact")]
    public Task<PaymentDto> Verify(string reference, CancellationToken ct) =>
        payments.VerifyOwned(reference, ct);

    [HttpPost("webhooks/paystack"), AllowAnonymous, RequestSizeLimit(1048576)]
    [ProducesResponseType(200)]
    public async Task<IActionResult> Paystack(CancellationToken ct)
    {
        await payments.Receive(
            await Raw(ct),
            Request.Headers["Paystack-Signature"].ToString(),
            Request.Headers["x-paystack-signature"].ToString(),
            ct
        );
        return Ok();
    }

    private async Task<byte[]> Raw(CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        await Request.Body.CopyToAsync(buffer, ct);
        return buffer.ToArray();
    }
}
