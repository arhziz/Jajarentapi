using JajaRent.Domain;

namespace JajaRent.Application;

public sealed class EngagementService(
    IStore store,
    ICurrentUser user,
    ListingService listings,
    IIdentityService identity
)
{
    public async Task<ProfileDto> Profile(CancellationToken ct) =>
        ProfileDto(
            await store.Required(store.Query<UserProfile>().Where(p => p.UserId == user.Id), ct)
        );

    private static ProfileDto ProfileDto(UserProfile p) =>
        new(p.Id, p.DisplayName, p.ContactEmail, p.ContactPhone, p.ShareEmail, p.SharePhone);

    public async Task<ProfileDto> UpdateProfile(ProfileRequest r, CancellationToken ct)
    {
        var p = await store.Required(
            store.Query<UserProfile>().Where(p => p.UserId == user.Id),
            ct
        );
        var account = await identity.Get(user.Id, ct);
        if (
            r.ShareEmail
            && (
                !account.EmailVerified
                || !string.Equals(r.ContactEmail, account.Email, StringComparison.OrdinalIgnoreCase)
            )
        )
            throw new ApiException(400, "Only your verified account email can be published.");
        if (r.SharePhone && (!account.PhoneVerified || r.ContactPhone != account.Phone))
            throw new ApiException(400, "Only your verified account phone can be published.");
        p.DisplayName = r.DisplayName;
        p.ContactEmail = r.ContactEmail;
        p.ContactPhone = r.ContactPhone;
        p.ShareEmail = r.ShareEmail;
        p.SharePhone = r.SharePhone;
        await store.Save(ct);
        return ProfileDto(p);
    }

    public async Task<Page<PropertyDto>> Favorites(PageRequest page, CancellationToken ct)
    {
        var ids = store
            .Query<Favorite>()
            .Where(f => f.ClientId == user.Id)
            .Select(f => f.PropertyId);
        var result = await store.Page(
            listings
                .PublicQuery()
                .Where(p => ids.Contains(p.Id))
                .OrderByDescending(p => p.PublishedAt)
                .ThenBy(p => p.Id),
            page,
            ct
        );
        return new(
            result.Items.Select(p => listings.Dto(p)).ToList(),
            result.Total,
            result.PageNumber,
            result.PageSize
        );
    }

    public async Task Favorite(Guid id, bool add, CancellationToken ct)
    {
        await using var tx = await store.Begin($"favorite:{user.Id}:{id}", ct);
        var f = await store.First(
            store.Query<Favorite>().Where(f => f.ClientId == user.Id && f.PropertyId == id),
            ct
        );
        if (add)
        {
            await store.Required(listings.PublicQuery().Where(p => p.Id == id), ct);
            if (f == null)
                store.Add(new Favorite { ClientId = user.Id, PropertyId = id });
        }
        else if (f != null)
            store.Remove(f);
        await store.Save(ct);
        await tx.Commit(ct);
    }

    public async Task<Guid> Inquire(Guid id, string text, CancellationToken ct)
    {
        var p = await store.Required(listings.PublicQuery().Where(p => p.Id == id), ct);
        if (p.OwnerId == user.Id)
            throw new ApiException(400, "You cannot enquire about your own property.");
        var i = new Inquiry
        {
            PropertyId = id,
            ClientId = user.Id,
            Message = text,
        };
        var c = new Conversation
        {
            InquiryId = i.Id,
            ClientId = user.Id,
            AdvertiserId = p.OwnerId,
        };
        store.Add(i);
        store.Add(c);
        store.Add(
            new Message
            {
                ConversationId = c.Id,
                SenderId = user.Id,
                Body = text,
            }
        );
        store.Notify(p.OwnerId, "inquiry", c.Id);
        await store.Save(ct);
        return c.Id;
    }

    public Task<Page<InquiryDto>> Enquiries(bool advertiser, PageRequest page, CancellationToken ct)
    {
        var owned = store.Query<Property>().Where(p => p.OwnerId == user.Id).Select(p => p.Id);
        var q = store.Query<Inquiry>();
        q = advertiser
            ? q.Where(i => owned.Contains(i.PropertyId))
            : q.Where(i => i.ClientId == user.Id);
        return store.Page(
            q.OrderByDescending(i => i.CreatedAt)
                .ThenBy(i => i.Id)
                .Select(i => new InquiryDto(
                    i.Id,
                    i.PropertyId,
                    i.ClientId,
                    i.Message,
                    i.Status,
                    i.CreatedAt
                )),
            page,
            ct
        );
    }

    private Task<Conversation> Conversation(Guid id, CancellationToken ct) =>
        store.Required(
            store
                .Query<Conversation>()
                .Where(c => c.Id == id && (c.ClientId == user.Id || c.AdvertiserId == user.Id)),
            ct
        );

    public Task<Page<ConversationDto>> Conversations(PageRequest page, CancellationToken ct) =>
        store.Page(
            store
                .Query<Conversation>()
                .Where(c => c.ClientId == user.Id || c.AdvertiserId == user.Id)
                .OrderByDescending(c => c.CreatedAt)
                .ThenBy(c => c.Id)
                .Select(c => new ConversationDto(c.Id, c.InquiryId, c.ClientId, c.AdvertiserId)),
            page,
            ct
        );

    public async Task<Page<MessageDto>> Messages(Guid id, PageRequest page, CancellationToken ct)
    {
        await Conversation(id, ct);
        return await store.Page(
            store
                .Query<Message>()
                .Where(m => m.ConversationId == id)
                .OrderByDescending(m => m.CreatedAt)
                .ThenBy(m => m.Id)
                .Select(m => new MessageDto(m.Id, m.SenderId, m.Body, m.CreatedAt, m.ReadAt)),
            page,
            ct
        );
    }

    public async Task<MessageDto> Send(Guid id, string body, CancellationToken ct)
    {
        await using var tx = await store.Begin("conversation:" + id, ct);
        var c = await Conversation(id, ct);
        var m = new Message
        {
            ConversationId = id,
            SenderId = user.Id,
            Body = body,
        };
        store.Add(m);
        if (user.Id == c.AdvertiserId)
        {
            var i = await store.Required(
                store.Query<Inquiry>().Where(i => i.Id == c.InquiryId),
                ct
            );
            i.Status = InquiryStatus.Replied;
        }
        store.Notify(user.Id == c.ClientId ? c.AdvertiserId : c.ClientId, "message", id);
        await store.Save(ct);
        await tx.Commit(ct);
        return new(m.Id, m.SenderId, m.Body, m.CreatedAt, m.ReadAt);
    }

    public async Task Read(Guid id, CancellationToken ct)
    {
        await Conversation(id, ct);
        var rows = await store.List(
            store
                .Query<Message>()
                .Where(m => m.ConversationId == id && m.SenderId != user.Id && m.ReadAt == null)
                .Take(1000),
            ct
        );
        foreach (var m in rows)
            m.ReadAt = DateTimeOffset.UtcNow;
        await store.Save(ct);
    }

    public async Task<Guid> Report(Guid id, string reason, CancellationToken ct)
    {
        await store.Required(listings.PublicQuery().Where(p => p.Id == id), ct);
        var r = new Report
        {
            UserId = user.Id,
            PropertyId = id,
            Reason = reason,
        };
        store.Add(r);
        await store.Save(ct);
        return r.Id;
    }

    public Task<Page<NotificationDto>> Notifications(PageRequest page, CancellationToken ct) =>
        store.Page(
            store
                .Query<Notification>()
                .Where(n => n.UserId == user.Id)
                .OrderByDescending(n => n.CreatedAt)
                .ThenBy(n => n.Id)
                .Select(n => new NotificationDto(n.Id, n.Kind, n.TargetId, n.CreatedAt, n.ReadAt)),
            page,
            ct
        );

    public async Task ReadNotification(Guid id, CancellationToken ct)
    {
        var n = await store.Required(
            store.Query<Notification>().Where(n => n.Id == id && n.UserId == user.Id),
            ct
        );
        n.ReadAt = DateTimeOffset.UtcNow;
        await store.Save(ct);
    }

    public async Task<Guid> Device(DeviceRequest r, CancellationToken ct)
    {
        var hash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(
                System.Text.Encoding.UTF8.GetBytes(r.InstallationId)
            )
        );
        await using var tx = await store.Begin("device:" + hash, ct);
        var d = await store.First(store.Query<Device>().Where(d => d.TokenHash == hash), ct);
        if (d != null && d.UserId != user.Id)
            throw new ApiException(
                409,
                "Device is already registered. Remove it from the previous account first."
            );
        if (d == null)
        {
            d = new Device
            {
                UserId = user.Id,
                Token = r.InstallationId,
                TokenHash = hash,
                Platform = r.Platform,
            };
            store.Add(d);
        }
        await store.Save(ct);
        await tx.Commit(ct);
        return d.Id;
    }

    public async Task DeleteDevice(Guid id, CancellationToken ct)
    {
        var d = await store.Required(
            store.Query<Device>().Where(d => d.Id == id && d.UserId == user.Id),
            ct
        );
        store.Remove(d);
        await store.Save(ct);
    }
}
