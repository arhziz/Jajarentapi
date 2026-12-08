using System.Security.Cryptography;
using System.Text.Json;
using JajaRent.Domain;

namespace JajaRent.Application;

public sealed class PaymentService(
    IStore store,
    ICurrentUser user,
    ListingService listings,
    IIdentityService identity,
    IPaymentGateway gateway,
    ProductOptions options
)
{
    public static PaymentDto Dto(Payment p) =>
        new(
            p.Reference,
            p.UserId,
            p.PropertyId,
            p.PackageId,
            p.AmountMinor,
            p.Currency,
            p.Status,
            p.CheckoutUrl,
            p.CreatedAt
        );

    public static PackageDto Dto(PromotionPackage p) =>
        new(p.Id, p.Name, p.Kind, p.AmountMinor, p.Currency, p.DurationDays, p.Active);

    public async Task<List<PackageDto>> Packages(ListingType listingType, CancellationToken ct) =>
        listingType == ListingType.Rent
            ? []
            : (
                await store.List(
                    store
                        .Query<PromotionPackage>()
                        .Where(p => p.Active)
                        .OrderBy(p => p.AmountMinor),
                    ct
                )
            )
                .Select(Dto)
                .ToList();

    public async Task<PaymentDto> Checkout(
        Guid id,
        Guid packageId,
        string key,
        CancellationToken ct
    )
    {
        if (!options.PaymentsEnabled)
            throw new ApiException(503, "Payments are not configured.");
        if (string.IsNullOrWhiteSpace(key) || key.Length > 100)
            throw new ApiException(
                400,
                "An Idempotency-Key header of at most 100 characters is required."
            );
        await using var tx = await store.Begin($"checkout:{user.Id}:{key}", ct);
        var property = await listings.Owned(id, ct);
        property.EnsurePromotable();
        var existing = await store.First(
            store.Query<Payment>().Where(p => p.UserId == user.Id && p.IdempotencyKey == key),
            ct
        );
        if (existing != null)
        {
            if (existing.PropertyId != id || existing.PackageId != packageId)
                throw new ApiException(409, "Idempotency key was used for a different purchase.");
            return Dto(existing);
        }
        var package = await store.Required(
            store.Query<PromotionPackage>().Where(p => p.Id == packageId && p.Active),
            ct
        );
        var account = await identity.Get(user.Id, ct);
        if (!account.EmailVerified)
            throw new ApiException(409, "Verify your email before checkout.");
        var payment = new Payment
        {
            UserId = user.Id,
            PropertyId = id,
            PackageId = package.Id,
            Reference = "jr_" + Guid.NewGuid().ToString("N"),
            IdempotencyKey = key,
            AmountMinor = package.AmountMinor,
            Currency = package.Currency,
            DurationDays = package.DurationDays,
            Kind = package.Kind,
            CustomerEmail = account.Email,
        };
        store.Add(payment);
        await store.Save(ct);
        await tx.Commit(ct);
        // Persist reference before contacting Paystack: an ambiguous timeout can be reconciled safely.
        payment.CheckoutUrl = await gateway.Initialize(payment, ct);
        await store.Save(ct);
        return Dto(payment);
    }

    public async Task<PaymentDto> Get(string reference, CancellationToken ct) =>
        Dto(
            await store.Required(
                store.Query<Payment>().Where(p => p.Reference == reference && p.UserId == user.Id),
                ct
            )
        );

    public async Task<PaymentDto> VerifyOwned(string reference, CancellationToken ct)
    {
        await Get(reference, ct);
        await Verify(reference, ct);
        return await Get(reference, ct);
    }

    public async Task Verify(string reference, CancellationToken ct)
    {
        var verified = await gateway.Verify(reference, ct);
        await using var tx = await store.Begin("payment:" + reference, ct);
        var p = await store.Required(
            store.Query<Payment>().Where(p => p.Reference == reference),
            ct
        );
        if (p.Status == PaymentStatus.Succeeded)
            return;
        p.Verify(
            verified.Reference,
            verified.AmountMinor,
            verified.Currency,
            verified.Email,
            verified.Successful
        );
        // Closing after checkout never republishes a listing. Search only includes published properties.
        var now = DateTimeOffset.UtcNow;
        store.Add(
            new PropertyPromotion
            {
                PropertyId = p.PropertyId,
                PaymentId = p.Id,
                Kind = p.Kind,
                StartsAt = now,
                EndsAt = now.AddDays(p.DurationDays),
            }
        );
        store.Notify(p.UserId, "promotion_activated", p.PropertyId);
        await store.Save(ct);
        await tx.Commit(ct);
    }

    public async Task Receive(byte[] body, string signature, string legacy, CancellationToken ct)
    {
        if (!gateway.ValidateWebhook(body, signature, legacy))
            throw new ApiException(401, "Invalid webhook signature.");
        using var json = JsonDocument.Parse(body);
        var root = json.RootElement;
        if (!root.TryGetProperty("event", out var e) || e.GetString() != "charge.success")
            return;
        var reference = root.GetProperty("data").GetProperty("reference").GetString()
            ?? throw new ApiException(400, "Missing payment reference.");
        if (reference.Length > 100)
            throw new ApiException(400, "Invalid reference.");
        var eventKey = "charge.success:" + reference;
        await using var tx = await store.Begin("webhook:paystack:" + eventKey, ct);
        if (
            await store.Count(
                store
                    .Query<WebhookReceipt>()
                    .Where(w => w.Provider == "paystack" && w.EventKey == eventKey),
                ct
            ) == 0
        )
        {
            store.Add(
                new WebhookReceipt
                {
                    Provider = "paystack",
                    EventKey = eventKey,
                    Reference = reference,
                }
            );
            await store.Save(ct);
        }
        await tx.Commit(ct);
    }

    public Task<Page<PaymentDto>> Payments(PageRequest page, CancellationToken ct) =>
        store.Page(
            store
                .Query<Payment>()
                .Where(p => p.UserId == user.Id)
                .OrderByDescending(p => p.CreatedAt)
                .ThenBy(p => p.Id)
                .Select(p => new PaymentDto(
                    p.Reference,
                    p.UserId,
                    p.PropertyId,
                    p.PackageId,
                    p.AmountMinor,
                    p.Currency,
                    p.Status,
                    p.CheckoutUrl,
                    p.CreatedAt
                )),
            page,
            ct
        );

    public async Task<Page<PromotionDto>> Promotions(
        Guid? propertyId,
        PageRequest page,
        CancellationToken ct
    )
    {
        if (propertyId.HasValue)
            await listings.Owned(propertyId.Value, ct);
        var owned = store.Query<Property>().Where(p => p.OwnerId == user.Id).Select(p => p.Id);
        return await store.Page(
            store
                .Query<PropertyPromotion>()
                .Where(p =>
                    owned.Contains(p.PropertyId)
                    && (!propertyId.HasValue || p.PropertyId == propertyId)
                )
                .OrderByDescending(p => p.CreatedAt)
                .ThenBy(p => p.Id)
                .Select(p => new PromotionDto(p.Id, p.PropertyId, p.Kind, p.StartsAt, p.EndsAt)),
            page,
            ct
        );
    }
}
