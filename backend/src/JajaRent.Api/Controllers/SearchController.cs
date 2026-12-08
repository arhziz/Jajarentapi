using JajaRent.Application;
using JajaRent.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JajaRent.Api.Controllers;

[AllowAnonymous]
public sealed class SearchController(ListingService listings, ProductOptions options)
    : ApiControllerBase
{
    [HttpGet("app/config")]
    public AppConfigDto Config() =>
        new(
            "v1",
            Roles.Public,
            new(options.PaymentsEnabled, true, true),
            options.Currencies,
            options.KycRequiredRoles
        );

    [HttpGet("home")]
    public async Task<HomeDto> Home(CancellationToken ct) =>
        new(
            options.PropertyTypes,
            await listings.Search(new() { Featured = true, PageSize = 10 }, ct),
            await listings.Search(new() { PageSize = 10 }, ct)
        );

    [HttpGet("properties/featured")]
    public Task<Page<PropertyDto>> Featured([FromQuery] PageRequest page, CancellationToken ct) =>
        listings.Search(
            new()
            {
                Featured = true,
                PageNumber = page.PageNumber,
                PageSize = page.PageSize,
            },
            ct
        );

    [HttpGet("properties")]
    public Task<Page<PropertyDto>> Search(
        [FromQuery] SearchRequest request,
        CancellationToken ct
    ) => listings.Search(request, ct);

    [HttpGet("properties/{propertyId:guid}")]
    public Task<PropertyDto> Detail(Guid propertyId, CancellationToken ct) =>
        listings.PublicDetail(propertyId, ct);

    [HttpGet("properties/{propertyId:guid}/contact"), EnableRateLimiting("contact")]
    public Task<ContactDto> Contact(Guid propertyId, CancellationToken ct) =>
        listings.Contact(propertyId, ct);

    [HttpGet("locations/suggestions")]
    public Task<Page<string>> Suggestions(
        [FromQuery] PageRequest page,
        [FromQuery, System.ComponentModel.DataAnnotations.MaxLength(100)] string? term,
        CancellationToken ct
    ) => listings.Suggestions(term, page, ct);

    [HttpGet("property-types")]
    public IReadOnlyList<string> Types() => options.PropertyTypes;

    [HttpGet("amenities")]
    public Task<List<LookupDto>> Amenities(CancellationToken ct) => listings.Amenities(ct);
}

public record AppConfigDto(
    string ApiVersion,
    IReadOnlyList<string> AccountRoles,
    FeatureFlags Features,
    IReadOnlyList<string> Currencies,
    IReadOnlyList<string> KycRequiredRoles
);

public record FeatureFlags(bool PaidPromotions, bool Messaging, bool Favorites);
