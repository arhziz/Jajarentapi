using JajaRent.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JajaRent.Api.Controllers;

public sealed class BookingController(BookingService bookings) : ApiControllerBase
{
    [Authorize(Roles = "Tenant,Buyer"), HttpPost("properties/{propertyId:guid}/inspections")]
    public Task<BookingDto> RequestInspection(
        Guid propertyId,
        InspectionRequest request,
        [FromHeader(Name = "Idempotency-Key")] string key,
        CancellationToken ct
    ) => bookings.Request(propertyId, request.ScheduledAt, key, ct);

    [HttpGet("me/inspections")]
    public Task<Page<BookingDto>> Mine([FromQuery] PageRequest page, CancellationToken ct) =>
        bookings.List(false, page, ct);

    [Authorize(Policy = "Advertiser"), HttpGet("advertiser/inspections")]
    public Task<Page<BookingDto>> Requests([FromQuery] PageRequest page, CancellationToken ct) =>
        bookings.List(true, page, ct);

    [Authorize(Policy = "Advertiser"), HttpPost("advertiser/inspections/{id:guid}/accept")]
    public Task<BookingDto> Accept(Guid id, CancellationToken ct) => bookings.Decide(id, true, ct);

    [Authorize(Policy = "Advertiser"), HttpPost("advertiser/inspections/{id:guid}/decline")]
    public Task<BookingDto> Decline(Guid id, CancellationToken ct) =>
        bookings.Decide(id, false, ct);

    [HttpPost("me/inspections/{id:guid}/checkout")]
    public Task<InspectionCheckout> Checkout(Guid id, CancellationToken ct) =>
        bookings.Checkout(id, ct);
}
