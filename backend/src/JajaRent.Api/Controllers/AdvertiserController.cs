using JajaRent.Application;
using JajaRent.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JajaRent.Api.Controllers;

[Authorize(Policy = "Advertiser")]
public sealed class AdvertiserController(
    ListingService listings,
    MediaService media,
    EngagementService engagement,
    PaymentService payments
) : ApiControllerBase
{
    [HttpGet("advertiser/dashboard")]
    public Task<DashboardDto> Dashboard(CancellationToken ct) => listings.Dashboard(ct);

    [HttpGet("advertiser/properties")]
    public Task<Page<PropertyDto>> List(
        [FromQuery] PropertyStatus? status,
        [FromQuery] PageRequest page,
        CancellationToken ct
    ) => listings.OwnerList(status, page, ct);

    [HttpPost("advertiser/properties")]
    public Task<PropertyDto> Create(PropertyRequest request, CancellationToken ct) =>
        listings.Create(request, ct);

    [HttpGet("advertiser/properties/{propertyId:guid}")]
    public Task<PropertyDto> Get(Guid propertyId, CancellationToken ct) =>
        listings.OwnerDetail(propertyId, ct);

    [HttpPatch("advertiser/properties/{propertyId:guid}")]
    public Task<PropertyDto> Update(
        Guid propertyId,
        PropertyRequest request,
        CancellationToken ct
    ) => listings.Update(propertyId, request, ct);

    [HttpPost("advertiser/properties/{propertyId:guid}/submit")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Submit(Guid propertyId, CancellationToken ct)
    {
        await listings.Submit(propertyId, ct);
        return NoContent();
    }

    [HttpPost("advertiser/properties/{propertyId:guid}/close")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Close(Guid propertyId, CancellationToken ct)
    {
        await listings.Close(propertyId, ct);
        return NoContent();
    }

    [HttpGet("advertiser/properties/{propertyId:guid}/images")]
    public Task<List<ImageDto>> Images(Guid propertyId, CancellationToken ct) =>
        media.OwnerImages(propertyId, ct);

    [HttpPost("advertiser/properties/{propertyId:guid}/images/upload-url")]
    public Task<UploadDto> ImageUpload(Guid propertyId, UploadRequest r, CancellationToken ct) =>
        media.Upload(propertyId, r, false, ct);

    [HttpPost("advertiser/properties/{propertyId:guid}/images/complete")]
    public Task<Guid> ImageComplete(
        Guid propertyId,
        UploadCompleteRequest r,
        CancellationToken ct
    ) => media.Complete(propertyId, r, false, ct);

    [HttpPatch("advertiser/properties/{propertyId:guid}/images/order")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> ImageOrder(
        Guid propertyId,
        ImageOrderRequest r,
        CancellationToken ct
    )
    {
        await media.Reorder(propertyId, r, ct);
        return NoContent();
    }

    [HttpDelete("advertiser/properties/{propertyId:guid}/images/{imageId:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> DeleteImage(
        Guid propertyId,
        Guid imageId,
        CancellationToken ct
    )
    {
        await media.Delete(propertyId, imageId, ct);
        return NoContent();
    }

    [HttpGet("advertiser/properties/{propertyId:guid}/documents")]
    public Task<Page<DocumentDto>> Documents(
        Guid propertyId,
        [FromQuery] PageRequest page,
        CancellationToken ct
    ) => media.Documents(propertyId, page, ct);

    [HttpPost("advertiser/properties/{propertyId:guid}/documents/upload-url")]
    public Task<UploadDto> DocumentUpload(Guid propertyId, UploadRequest r, CancellationToken ct) =>
        media.Upload(propertyId, r, true, ct);

    [HttpPost("advertiser/properties/{propertyId:guid}/documents/complete")]
    public Task<Guid> DocumentComplete(
        Guid propertyId,
        UploadCompleteRequest r,
        CancellationToken ct
    ) => media.Complete(propertyId, r, true, ct);

    [HttpGet("advertiser/enquiries")]
    public Task<Page<InquiryDto>> Enquiries([FromQuery] PageRequest page, CancellationToken ct) =>
        engagement.Enquiries(true, page, ct);

    [HttpGet("advertiser/payments")]
    public Task<Page<PaymentDto>> Payments([FromQuery] PageRequest page, CancellationToken ct) =>
        payments.Payments(page, ct);

    [HttpGet("advertiser/promotions")]
    public Task<Page<PromotionDto>> Promotions(
        [FromQuery] PageRequest page,
        CancellationToken ct
    ) => payments.Promotions(null, page, ct);

    [HttpGet("advertiser/properties/{propertyId:guid}/promotions")]
    public Task<Page<PromotionDto>> Promotions(
        Guid propertyId,
        [FromQuery] PageRequest page,
        CancellationToken ct
    ) => payments.Promotions(propertyId, page, ct);

    [HttpPost("advertiser/properties/{propertyId:guid}/promotions/checkout")]
    public Task<PaymentDto> Checkout(
        Guid propertyId,
        CheckoutRequest r,
        [FromHeader(Name = "Idempotency-Key")] string key,
        CancellationToken ct
    ) => payments.Checkout(propertyId, r.PackageId, key, ct);
}
