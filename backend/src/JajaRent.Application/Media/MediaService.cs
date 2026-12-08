using JajaRent.Domain;

namespace JajaRent.Application;

public sealed class MediaService(
    IStore store,
    ICurrentUser user,
    ListingService listings,
    IImageStorageService storage
)
{
    public async Task<UploadDto> Upload(
        Guid propertyId,
        UploadRequest r,
        bool document,
        CancellationToken ct
    )
    {
        var p = await listings.Owned(propertyId, ct);
        p.EnsureEditable();
        if (!document && p.Images.Count >= 100)
            throw new ApiException(400, "A listing supports at most 100 images.");
        string[] types = document
            ? ["application/pdf", "image/jpeg", "image/png"]
            : ["image/jpeg", "image/png", "image/webp"];
        if (
            !types.Contains(r.ContentType)
            || r.Size <= 0
            || r.Size > (document ? 20 : 10) * 1024 * 1024
        )
            throw new ApiException(400, "Unsupported upload type or size.");
        var intent = new UploadIntent
        {
            PropertyId = propertyId,
            OwnerId = user.Id,
            ContentType = r.ContentType,
            Size = r.Size,
            IsDocument = document,
            ExpiresAt = DateTimeOffset.UtcNow.AddMinutes(5),
        };
        intent.StorageKey = $"staging/{user.Id:N}/{propertyId:N}/{intent.Id:N}";
        var url = await storage.CreateUploadUrl(
            intent.StorageKey,
            r.ContentType,
            document,
            intent.ExpiresAt,
            ct
        );
        store.Add(intent);
        await store.Save(ct);
        return new(intent.Id, url, intent.ExpiresAt, r.ContentType);
    }

    public async Task<Guid> Complete(
        Guid propertyId,
        UploadCompleteRequest r,
        bool document,
        CancellationToken ct
    )
    {
        await using var tx = await store.Begin("property:" + propertyId, ct);
        var p = await listings.Owned(propertyId, ct);
        var upload = await store.Required(
            store
                .Query<UploadIntent>()
                .Where(u =>
                    u.Id == r.UploadId
                    && u.PropertyId == propertyId
                    && u.OwnerId == user.Id
                    && u.IsDocument == document
                ),
            ct
        );
        if (upload.CompletedId.HasValue)
            return upload.CompletedId.Value;
        p.EnsureEditable();
        if (upload.ExpiresAt < DateTimeOffset.UtcNow)
            throw new ApiException(409, "Upload expired. Request a new upload URL.");
        if (
            !upload.StorageKey.StartsWith(
                $"staging/{user.Id:N}/{propertyId:N}/",
                StringComparison.Ordinal
            )
        )
            throw new ApiException(400, "Invalid upload intent.");
        var obj = await storage.Inspect(upload.StorageKey, document, ct)
            ?? throw new ApiException(409, "Uploaded object does not exist.");
        if (obj.Size != upload.Size || obj.ContentType != upload.ContentType)
            throw new ApiException(400, "Uploaded metadata does not match the intent.");
        // Copy out of the PUT-writable staging key, preventing replacement after completion.
        var key = await storage.FinalizeUpload(upload.StorageKey, document, obj.ETag, ct);
        Guid id;
        if (document)
        {
            var d = new PropertyDocument
            {
                PropertyId = propertyId,
                StorageKey = key,
                ContentType = upload.ContentType,
            };
            store.Add(d);
            id = d.Id;
        }
        else
        {
            if (p.Images.Any(i => i.SortOrder == r.SortOrder))
                throw new ApiException(409, "Image position is already occupied.");
            var i = new PropertyImage
            {
                PropertyId = propertyId,
                StorageKey = key,
                SortOrder = r.SortOrder,
                AltText = r.AltText,
            };
            p.Images.Add(i);
            store.Add(i);
            id = i.Id;
        }
        upload.CompletedId = id;
        await store.Save(ct);
        await tx.Commit(ct);
        return id;
    }

    public async Task Reorder(Guid id, ImageOrderRequest r, CancellationToken ct)
    {
        await using var tx = await store.Begin("property:" + id, ct);
        var p = await listings.Owned(id, ct);
        p.EnsureEditable();
        if (
            r.ImageIds.Distinct().Count() != r.ImageIds.Length
            || !p.Images.Select(i => i.Id).Order().SequenceEqual(r.ImageIds.Order())
        )
            throw new ApiException(400, "Supply each existing image exactly once.");
        // Temporary negative positions avoid unique-index collisions while swapping positions.
        for (var i = 0; i < p.Images.Count; i++)
            p.Images[i].SortOrder = -i - 1;
        await store.Save(ct);
        for (var i = 0; i < r.ImageIds.Length; i++)
            p.Images.Single(x => x.Id == r.ImageIds[i]).SortOrder = i;
        await store.Save(ct);
        await tx.Commit(ct);
    }

    public async Task Delete(Guid id, Guid imageId, CancellationToken ct)
    {
        await using var tx = await store.Begin("property:" + id, ct);
        var p = await listings.Owned(id, ct);
        p.EnsureEditable();
        var i = p.Images.SingleOrDefault(x => x.Id == imageId)
            ?? throw new ApiException(404, "Image not found.");
        store.Remove(i);
        await store.Save(ct);
        await tx.Commit(ct);
    }

    public async Task<List<ImageDto>> OwnerImages(Guid id, CancellationToken ct)
    {
        var p = await listings.Owned(id, ct);
        var result = new List<ImageDto>();
        foreach (var i in p.Images.OrderBy(i => i.SortOrder))
            result.Add(
                new(i.Id, await storage.PrivateUrl(i.StorageKey, ct), i.SortOrder, i.AltText)
            );
        return result;
    }

    public async Task<Page<DocumentDto>> Documents(Guid id, PageRequest page, CancellationToken ct)
    {
        await listings.Owned(id, ct);
        return await store.Page(
            store
                .Query<PropertyDocument>()
                .Where(d => d.PropertyId == id)
                .OrderByDescending(d => d.CreatedAt)
                .ThenBy(d => d.Id)
                .Select(d => new DocumentDto(
                    d.Id,
                    d.PropertyId,
                    d.Status,
                    d.ReviewReason,
                    d.CreatedAt
                )),
            page,
            ct
        );
    }

    public async Task<string> DocumentUrl(Guid id, CancellationToken ct)
    {
        var d = await store.Required(store.Query<PropertyDocument>().Where(d => d.Id == id), ct);
        if (!user.IsAdmin)
            await listings.Owned(d.PropertyId, ct);
        return await storage.PrivateUrl(d.StorageKey, ct);
    }
}
