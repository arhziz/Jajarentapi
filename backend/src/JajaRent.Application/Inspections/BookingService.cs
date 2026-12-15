using JajaRent.Domain;

namespace JajaRent.Application;

public record InspectionRequest(DateTimeOffset ScheduledAt);

public record BookingDto(
    Guid Id,
    Guid PropertyId,
    DateTimeOffset ScheduledAt,
    DateTimeOffset ExpiresAt,
    BookingStatus Status,
    long AmountMinor,
    string Currency,
    string Rules
);

public record InspectionCheckout(string Reference, string Url);

public sealed class BookingService(
    IStore store,
    ICurrentUser user,
    IIdentityService identity,
    IPaymentGateway gateway,
    ProductOptions options
)
{
    private static DateTimeOffset Earlier(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;

    private static bool Waiting(BookingStatus s) =>
        s is BookingStatus.PendingAdvertiser or BookingStatus.AwaitingPayment;

    private static BookingDto Dto(InspectionBooking b) =>
        new(
            b.Id,
            b.PropertyId,
            b.ScheduledAt,
            b.ExpiresAt,
            Waiting(b.Status) && b.ExpiresAt <= DateTimeOffset.UtcNow
                ? BookingStatus.Expired
                : b.Status,
            b.AmountMinor,
            b.Currency,
            b.Rules
        );

    public async Task<BookingDto> Request(
        Guid propertyId,
        DateTimeOffset time,
        string key,
        CancellationToken ct
    )
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 100)
            throw new ApiException(400, "Supply an Idempotency-Key of at most 100 characters.");
        time = time.ToUniversalTime();
        if (time.Ticks % TimeSpan.TicksPerMinute != 0)
            throw new ApiException(400, "Select an inspection time to the nearest minute.");
        await using var tx = await store.Begin("property:" + propertyId, ct);
        var previous = await store.First(
            store
                .Query<InspectionBooking>()
                .Where(b => b.ClientId == user.Id && b.RequestKey == key),
            ct
        );
        if (previous != null)
        {
            if (previous.PropertyId != propertyId || previous.ScheduledAt != time)
                throw new ApiException(409, "This request key was used for another inspection.");
            return Dto(previous);
        }
        var p = await store.Required(
            store
                .Query<Property>()
                .Where(p => p.Id == propertyId && p.Status == PropertyStatus.Published),
            ct
        );
        var terms = p.Inspection ?? throw new ApiException(409, "Inspections are unavailable.");
        if (p.OwnerId == user.Id)
            throw new ApiException(403, "You cannot book your own listing.");
        var now = DateTimeOffset.UtcNow;
        if (time <= now)
            throw new ApiException(400, "Select a future inspection time.");
        var occupied = store
            .Query<InspectionBooking>()
            .Where(b =>
                b.PropertyId == propertyId
                && b.ScheduledAt == time
                && (
                    b.Status == BookingStatus.Confirmed
                    || (
                        (
                            b.Status == BookingStatus.PendingAdvertiser
                            || b.Status == BookingStatus.AwaitingPayment
                        )
                        && b.ExpiresAt > now
                    )
                )
            );
        if (await store.Count(occupied, ct) != 0)
            throw new ApiException(409, "This inspection time is already reserved.");
        var booking = new InspectionBooking
        {
            PropertyId = p.Id,
            ClientId = user.Id,
            AdvertiserId = p.OwnerId,
            RequestKey = key,
            ScheduledAt = time,
            ExpiresAt = Earlier(time, now.AddHours(24)),
            AmountMinor = checked((long)(terms.Fee * 100)),
            Currency = terms.Currency,
            Rules = terms.Rules,
        };
        store.Add(booking);
        store.Notify(p.OwnerId, "inspection_requested", booking.Id);
        await store.Save(ct);
        await tx.Commit(ct);
        return Dto(booking);
    }

    public async Task<Page<BookingDto>> List(
        bool advertiser,
        PageRequest page,
        CancellationToken ct
    )
    {
        var query = store.Query<InspectionBooking>();
        query = advertiser
            ? query.Where(b => b.AdvertiserId == user.Id)
            : query.Where(b => b.ClientId == user.Id);
        var result = await store.Page(
            query.OrderByDescending(b => b.CreatedAt).ThenBy(b => b.Id),
            page,
            ct
        );
        return new(result.Items.Select(Dto).ToList(), result.Total, page.PageNumber, page.PageSize);
    }

    public async Task<BookingDto> Decide(Guid id, bool accept, CancellationToken ct)
    {
        await using var tx = await store.Begin("inspection:" + id, ct);
        var b = await store.Required(
            store.Query<InspectionBooking>().Where(b => b.Id == id && b.AdvertiserId == user.Id),
            ct
        );
        var now = DateTimeOffset.UtcNow;
        if (b.Status != BookingStatus.PendingAdvertiser || b.ExpiresAt <= now)
            throw new ApiException(409, "This request is no longer pending.");
        if (
            accept
            && await store.Count(
                store
                    .Query<Property>()
                    .Where(p => p.Id == b.PropertyId && p.Status == PropertyStatus.Published),
                ct
            ) == 0
        )
            throw new ApiException(409, "Listing is no longer available.");
        b.Status =
            !accept ? BookingStatus.Declined
            : b.AmountMinor == 0 ? BookingStatus.Confirmed
            : BookingStatus.AwaitingPayment;
        if (b.Status == BookingStatus.AwaitingPayment)
            b.ExpiresAt = Earlier(b.ScheduledAt, now.AddHours(1));
        store.Notify(b.ClientId, accept ? "inspection_accepted" : "inspection_declined", id);
        await store.Save(ct);
        await tx.Commit(ct);
        return Dto(b);
    }

    public async Task<InspectionCheckout> Checkout(Guid id, CancellationToken ct)
    {
        await using var tx = await store.Begin("inspection:" + id, ct);
        var b = await store.Required(
            store.Query<InspectionBooking>().Where(b => b.Id == id && b.ClientId == user.Id),
            ct
        );
        if (b.Status != BookingStatus.AwaitingPayment || b.ExpiresAt <= DateTimeOffset.UtcNow)
            throw new ApiException(409, "This inspection is not awaiting payment.");
        if (!options.PaymentsEnabled)
            throw new ApiException(503, "Payments are not configured.");
        var charge = await store.First(
            store.Query<InspectionCharge>().Where(c => c.BookingId == id),
            ct
        );
        if (charge == null)
        {
            var account = await identity.Get(user.Id, ct);
            if (!account.EmailVerified)
                throw new ApiException(409, "Verify your email before checkout.");
            charge = new InspectionCharge
            {
                BookingId = id,
                Reference = "insp-" + id.ToString("N"),
                CustomerEmail = account.Email,
                AmountMinor = b.AmountMinor,
                Currency = b.Currency,
            };
            store.Add(charge);
            await store.Save(ct);
        }
        await tx.Commit(ct);
        await using var init = await store.Begin("inspection-checkout:" + id, ct);
        // Project the persisted URL so concurrent retries see the latest committed value.
        var url = await store.First(
            store
                .Query<InspectionCharge>()
                .Where(c => c.Id == charge.Id)
                .Select(c => c.CheckoutUrl),
            ct
        );
        if (url == null)
        {
            url = await gateway.Initialize(charge, ct);
            charge.CheckoutUrl = url;
            await store.Save(ct);
        }
        await init.Commit(ct);
        return new(charge.Reference, url);
    }

    public async Task Verify(string reference, CancellationToken ct)
    {
        if (!Guid.TryParseExact(reference.AsSpan(5), "N", out var id))
            throw new ApiException(400, "Invalid inspection reference.");
        var verified = await gateway.Verify(reference, ct);
        await using var tx = await store.Begin("inspection:" + id, ct);
        var charge = await store.Required(
            store
                .Query<InspectionCharge>()
                .Where(c => c.BookingId == id && c.Reference == reference),
            ct
        );
        if (charge.VerifiedAt.HasValue)
            return;
        if (
            !verified.Successful
            || verified.Reference != reference
            || verified.AmountMinor != charge.AmountMinor
            || verified.Currency != charge.Currency
            || !string.Equals(
                verified.Email,
                charge.CustomerEmail,
                StringComparison.OrdinalIgnoreCase
            )
        )
            throw new ApiException(409, "Inspection payment verification did not match.");
        var b = await store.Required(store.Query<InspectionBooking>().Where(b => b.Id == id), ct);
        var now = DateTimeOffset.UtcNow;
        charge.VerifiedAt = now;
        b.Status =
            b.Status == BookingStatus.AwaitingPayment && now < b.ExpiresAt
                ? BookingStatus.Confirmed
                : BookingStatus.PaymentReview;
        var kind =
            b.Status == BookingStatus.Confirmed ? "inspection_paid" : "inspection_payment_review";
        store.Notify(b.AdvertiserId, kind, id);
        store.Notify(b.ClientId, kind, id);
        await store.Save(ct);
        await tx.Commit(ct);
    }

    public async Task ExpireDue(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var ids = await store.List(
            store
                .Query<InspectionBooking>()
                .Where(b =>
                    (
                        b.Status == BookingStatus.PendingAdvertiser
                        || b.Status == BookingStatus.AwaitingPayment
                    )
                    && b.ExpiresAt <= now
                )
                .OrderBy(b => b.ExpiresAt)
                .Take(100)
                .Select(b => b.Id),
            ct
        );
        foreach (var id in ids)
        {
            await using var tx = await store.Begin("inspection:" + id, ct);
            var b = await store.First(
                store
                    .Query<InspectionBooking>()
                    .Where(b =>
                        b.Id == id
                        && (
                            b.Status == BookingStatus.PendingAdvertiser
                            || b.Status == BookingStatus.AwaitingPayment
                        )
                        && b.ExpiresAt <= now
                    ),
                ct
            );
            if (b == null)
                continue;
            b.Status = BookingStatus.Expired;
            store.Notify(b.ClientId, "inspection_expired", id);
            store.Notify(b.AdvertiserId, "inspection_expired", id);
            await store.Save(ct);
            await tx.Commit(ct);
        }
    }
}
