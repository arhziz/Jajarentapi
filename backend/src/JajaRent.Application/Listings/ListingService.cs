using JajaRent.Domain;

namespace JajaRent.Application;

public sealed class ListingService(
    IStore store,
    ICurrentUser user,
    IImageStorageService storage,
    IIdentityService identity,
    ProductOptions options,
    ISearchIndex spatial
)
{
    public IQueryable<Property> PublicQuery() =>
        store.Query<Property>().Where(p => p.Status == PropertyStatus.Published);

    public Task<Property> Owned(Guid id, CancellationToken ct) =>
        store.Required(store.Query<Property>().Where(p => p.Id == id && p.OwnerId == user.Id), ct);

    public PropertyDto Dto(Property p, bool owner = false)
    {
        var exact = owner || p.Location.DiscloseExactAddress;
        return new(
            p.Id,
            owner ? p.OwnerId : null,
            p.Title,
            p.Description,
            p.PropertyType,
            p.ListingType,
            p.Price,
            p.Currency,
            p.RentPeriod,
            p.Bedrooms,
            p.Bathrooms,
            p.AreaSquareMetres,
            p.Status,
            p.PublishedAt,
            new(
                p.Location.Country,
                p.Location.Region,
                p.Location.City,
                p.Location.Neighborhood,
                exact ? p.Location.StreetAddress : null,
                exact ? p.Location.Coordinate : p.Location.Coordinate?.Approximate(),
                !exact
            ),
            p.Status == PropertyStatus.Published
                ? p
                    .Images.OrderBy(i => i.SortOrder)
                    .Select(i => new ImageDto(
                        i.Id,
                        storage.PublicUrl(i.StorageKey),
                        i.SortOrder,
                        i.AltText
                    ))
                    .ToList()
                : [],
            p.Amenities.Select(a => a.AmenityId).ToList(),
            p.Version,
            owner ? p.ReviewReason : null,
            p.Inspection
        );
    }

    public async Task<Page<PropertyDto>> Search(SearchRequest r, CancellationToken ct)
    {
        var q = PublicQuery();
        if (r.ListingType.HasValue)
            q = q.Where(p => p.ListingType == r.ListingType);
        if (r.City != null)
            q = q.Where(p => p.Location.City.ToLower() == r.City.ToLower());
        if (r.Region != null)
            q = q.Where(p => p.Location.Region.ToLower() == r.Region.ToLower());
        if (r.Neighborhood != null)
            q = q.Where(p => p.Location.Neighborhood.ToLower() == r.Neighborhood.ToLower());
        if (r.PropertyType != null)
            q = q.Where(p => p.PropertyType == r.PropertyType);
        if (r.Currency != null)
            q = q.Where(p => p.Currency == r.Currency);
        if (r.MinPrice.HasValue)
            q = q.Where(p => p.Price >= r.MinPrice);
        if (r.MaxPrice.HasValue)
            q = q.Where(p => p.Price <= r.MaxPrice);
        if (r.Bedrooms.HasValue)
            q = q.Where(p => p.Bedrooms >= r.Bedrooms);
        if (r.Bathrooms.HasValue)
            q = q.Where(p => p.Bathrooms >= r.Bathrooms);
        if (r.MinArea.HasValue)
            q = q.Where(p => p.AreaSquareMetres >= r.MinArea);
        if (r.MaxArea.HasValue)
            q = q.Where(p => p.AreaSquareMetres <= r.MaxArea);
        foreach (var id in r.AmenityIds.Distinct())
            q = q.Where(p => p.Amenities.Any(a => a.AmenityId == id));
        if (r.Featured)
        {
            var now = DateTimeOffset.UtcNow;
            var ids = store
                .Query<PropertyPromotion>()
                .Where(p => p.StartsAt <= now && p.EndsAt > now)
                .Select(p => p.PropertyId);
            q = q.Where(p => ids.Contains(p.Id));
        }
        q = spatial.ApplySpatial(q, r);
        q = r.Sort switch
        {
            "price_asc" => q.OrderBy(p => p.Price).ThenBy(p => p.Id),
            "price_desc" => q.OrderByDescending(p => p.Price).ThenBy(p => p.Id),
            _ => q.OrderByDescending(p => p.PublishedAt).ThenBy(p => p.Id),
        };
        var page = await store.Page(q, r, ct);
        return new(
            page.Items.Select(p => Dto(p)).ToList(),
            page.Total,
            page.PageNumber,
            page.PageSize
        );
    }

    public async Task<PropertyDto> PublicDetail(Guid id, CancellationToken ct) =>
        Dto(await store.Required(PublicQuery().Where(p => p.Id == id), ct));

    public async Task<PropertyDto> OwnerDetail(Guid id, CancellationToken ct) =>
        Dto(await Owned(id, ct), true);

    public async Task<Page<PropertyDto>> OwnerList(
        PropertyStatus? status,
        PageRequest page,
        CancellationToken ct
    )
    {
        var q = store.Query<Property>().Where(p => p.OwnerId == user.Id);
        if (status.HasValue)
            q = q.Where(p => p.Status == status);
        var result = await store.Page(
            q.OrderByDescending(p => p.CreatedAt).ThenBy(p => p.Id),
            page,
            ct
        );
        return new(
            result.Items.Select(p => Dto(p, true)).ToList(),
            result.Total,
            result.PageNumber,
            result.PageSize
        );
    }

    public async Task<PropertyDto> Create(PropertyRequest r, CancellationToken ct)
    {
        var p = new Property { OwnerId = user.Id };
        await Apply(p, r, ct);
        store.Add(p);
        await store.Save(ct);
        return Dto(p, true);
    }

    public async Task<PropertyDto> Update(Guid id, PropertyRequest r, CancellationToken ct)
    {
        await using var tx = await store.Begin("property:" + id, ct);
        var p = await Owned(id, ct);
        p.EnsureEditable();
        await Apply(p, r, ct);
        await store.Save(ct);
        await tx.Commit(ct);
        return Dto(p, true);
    }

    private async Task Apply(Property p, PropertyRequest r, CancellationToken ct)
    {
        if (!options.Currencies.Contains(r.Currency))
            throw new ApiException(400, "Currency is not enabled.");
        if (options.PropertyTypes.Length > 0 && !options.PropertyTypes.Contains(r.PropertyType))
            throw new ApiException(400, "Unknown property type.");
        if (r.Location.Latitude.HasValue != r.Location.Longitude.HasValue)
            throw new ApiException(400, "Both coordinates must be supplied.");
        var ids = r.AmenityIds.Distinct().ToArray();
        if (
            await store.Count(store.Query<Amenity>().Where(a => ids.Contains(a.Id)), ct)
            != ids.Length
        )
            throw new ApiException(400, "Unknown amenity.");
        if (
            r.Inspection is { } inspection
            && (
                inspection.Fee < 0
                || inspection.Fee > 999999999m
                || decimal.Round(inspection.Fee, 2) != inspection.Fee
                || !options.Currencies.Contains(inspection.Currency)
                || inspection.Rules is null
                || inspection.Rules.Length > 2000
            )
        )
            throw new ApiException(400, "Invalid inspection fee, currency or rules.");
        p.Inspection = r.Inspection;
        p.Title = r.Title.Trim();
        p.Description = r.Description.Trim();
        p.PropertyType = r.PropertyType;
        p.ListingType = r.ListingType;
        p.Price = r.Price;
        p.Currency = r.Currency;
        p.RentPeriod = r.RentPeriod;
        p.Bedrooms = r.Bedrooms;
        p.Bathrooms = r.Bathrooms;
        p.AreaSquareMetres = r.AreaSquareMetres;
        var l = p.Location;
        l.Country = r.Location.Country.Trim();
        l.Region = r.Location.Region.Trim();
        l.City = r.Location.City.Trim();
        l.Neighborhood = r.Location.Neighborhood.Trim();
        l.StreetAddress = r.Location.StreetAddress;
        l.Coordinate = r.Location.Latitude.HasValue
            ? new Coordinate(r.Location.Latitude.Value, r.Location.Longitude!.Value)
            : null;
        l.DiscloseExactAddress = r.Location.DiscloseExactAddress;
        foreach (var old in p.Amenities.Where(a => !ids.Contains(a.AmenityId)).ToList())
        {
            store.Remove(old);
            p.Amenities.Remove(old);
        }
        foreach (var id in ids.Where(id => !p.Amenities.Any(a => a.AmenityId == id)))
            p.Amenities.Add(new() { PropertyId = p.Id, AmenityId = id });
        p.Validate();
    }

    public async Task Submit(Guid id, CancellationToken ct)
    {
        await using var tx = await store.Begin("property:" + id, ct);
        var p = await Owned(id, ct);
        var account = await identity.Get(user.Id, ct);
        if (
            account.Roles.Intersect(options.KycRequiredRoles).Any()
            && await store.Count(
                store
                    .Query<KycVerification>()
                    .Where(k => k.UserId == user.Id && k.Status == KycStatus.Verified),
                ct
            ) == 0
        )
            throw new ApiException(409, "Advertiser KYC is required before submission.");
        if (
            options.OwnershipDocumentsRequired
            && await store.Count(
                store
                    .Query<PropertyDocument>()
                    .Where(d => d.PropertyId == id && d.Status == ReviewStatus.Approved),
                ct
            ) == 0
        )
            throw new ApiException(
                409,
                "An independently approved ownership document is required."
            );
        p.Submit();
        await store.Save(ct);
        await tx.Commit(ct);
    }

    public async Task Close(Guid id, CancellationToken ct)
    {
        await using var tx = await store.Begin("property:" + id, ct);
        var p = await Owned(id, ct);
        p.Close();
        await store.Save(ct);
        await tx.Commit(ct);
    }

    public async Task<ContactDto> Contact(Guid id, CancellationToken ct)
    {
        var p = await store.Required(PublicQuery().Where(p => p.Id == id), ct);
        var profile = await store.Required(
            store.Query<UserProfile>().Where(x => x.UserId == p.OwnerId),
            ct
        );
        return new(
            profile.DisplayName,
            profile.ShareEmail ? profile.ContactEmail : null,
            profile.SharePhone ? profile.ContactPhone : null
        );
    }

    public async Task<DashboardDto> Dashboard(CancellationToken ct)
    {
        var q = store.Query<Property>().Where(p => p.OwnerId == user.Id);
        return new(
            await store.Count(q.Where(p => p.Status == PropertyStatus.Draft), ct),
            await store.Count(q.Where(p => p.Status == PropertyStatus.PendingReview), ct),
            await store.Count(q.Where(p => p.Status == PropertyStatus.Published), ct),
            await store.Count(q.Where(p => p.Status == PropertyStatus.Closed), ct),
            await store.Count(
                store.Query<Inquiry>().Where(i => q.Select(p => p.Id).Contains(i.PropertyId)),
                ct
            )
        );
    }

    public Task<Page<string>> Suggestions(string? term, PageRequest page, CancellationToken ct) =>
        store.Page(
            PublicQuery()
                .Where(p => term == null || p.Location.City.ToLower().StartsWith(term.ToLower()))
                .Select(p => p.Location.City)
                .Distinct()
                .OrderBy(x => x),
            page,
            ct
        );

    public Task<List<LookupDto>> Amenities(CancellationToken ct) =>
        store.List(
            store.Query<Amenity>().OrderBy(a => a.Name).Select(a => new LookupDto(a.Id, a.Name)),
            ct
        );
}
