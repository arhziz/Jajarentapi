using JajaRent.Application;
using Microsoft.AspNetCore.Mvc;

namespace JajaRent.Api.Controllers;

public sealed class EngagementController(EngagementService engagement, MediaService media)
    : ApiControllerBase
{
    [HttpPost("properties/{propertyId:guid}/inquiries")]
    public Task<Guid> Inquire(Guid propertyId, TextRequest r, CancellationToken ct) =>
        engagement.Inquire(propertyId, r.Message, ct);

    [HttpPost("properties/{propertyId:guid}/reports")]
    public Task<Guid> Report(Guid propertyId, ReasonRequest r, CancellationToken ct) =>
        engagement.Report(propertyId, r.Reason, ct);

    [HttpGet("me/favorites")]
    public Task<Page<PropertyDto>> Favorites([FromQuery] PageRequest page, CancellationToken ct) =>
        engagement.Favorites(page, ct);

    [HttpPut("me/favorites/{propertyId:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Favorite(Guid propertyId, CancellationToken ct)
    {
        await engagement.Favorite(propertyId, true, ct);
        return NoContent();
    }

    [HttpDelete("me/favorites/{propertyId:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Unfavorite(Guid propertyId, CancellationToken ct)
    {
        await engagement.Favorite(propertyId, false, ct);
        return NoContent();
    }

    [HttpGet("me/enquiries")]
    public Task<Page<InquiryDto>> Enquiries([FromQuery] PageRequest page, CancellationToken ct) =>
        engagement.Enquiries(false, page, ct);

    [HttpGet("conversations")]
    public Task<Page<ConversationDto>> Conversations(
        [FromQuery] PageRequest page,
        CancellationToken ct
    ) => engagement.Conversations(page, ct);

    [HttpGet("conversations/{conversationId:guid}/messages")]
    public Task<Page<MessageDto>> Messages(
        Guid conversationId,
        [FromQuery] PageRequest page,
        CancellationToken ct
    ) => engagement.Messages(conversationId, page, ct);

    [HttpPost("conversations/{conversationId:guid}/messages")]
    public Task<MessageDto> Send(Guid conversationId, TextRequest r, CancellationToken ct) =>
        engagement.Send(conversationId, r.Message, ct);

    [HttpPost("conversations/{conversationId:guid}/read")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Read(Guid conversationId, CancellationToken ct)
    {
        await engagement.Read(conversationId, ct);
        return NoContent();
    }

    [HttpGet("me/notifications")]
    public Task<Page<NotificationDto>> Notifications(
        [FromQuery] PageRequest page,
        CancellationToken ct
    ) => engagement.Notifications(page, ct);

    [HttpPost("me/notifications/{notificationId:guid}/read")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> ReadNotification(Guid notificationId, CancellationToken ct)
    {
        await engagement.ReadNotification(notificationId, ct);
        return NoContent();
    }

    [HttpPost("me/devices")]
    public Task<Guid> RegisterDevice(DeviceRequest r, CancellationToken ct) =>
        engagement.Device(r, ct);

    [HttpDelete("me/devices/{deviceId:guid}")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> DeleteDevice(Guid deviceId, CancellationToken ct)
    {
        await engagement.DeleteDevice(deviceId, ct);
        return NoContent();
    }

    [HttpGet("property-documents/{documentId:guid}/download-url")]
    public async Task<SignedUrlDto> Download(Guid documentId, CancellationToken ct) =>
        new(await media.DocumentUrl(documentId, ct));
}

public record SignedUrlDto(string Url);
