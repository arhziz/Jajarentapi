using JajaRent.Domain;

namespace JajaRent.Application;

public sealed class AdminService(
    IStore store,
    ICurrentUser user,
    ListingService listings,
    ProductOptions options
)
{
    private void RequireAdmin()
    {
        if (!user.IsAdmin)
            throw new ApiException(403, "Admin role required.");
    }

    public async Task<Page<PropertyDto>> Properties(
        PropertyStatus? status,
        PageRequest page,
        CancellationToken ct
    )
    {
        RequireAdmin();
        var q = store.Query<Property>();
        if (status.HasValue)
            q = q.Where(p => p.Status == status);
        var result = await store.Page(q.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id), page, ct);
        return new(
            result.Items.Select(p => listings.Dto(p, true)).ToList(),
            result.Total,
            result.PageNumber,
            result.PageSize
        );
    }

    public async Task ReviewProperty(Guid id, bool approved, string reason, CancellationToken ct)
    {
        RequireAdmin();
        await using var tx = await store.Begin("property:" + id, ct);
        var p = await store.Required(store.Query<Property>().Where(p => p.Id == id), ct);
        p.Review(approved, reason);
        store.Audit(user.Id, approved ? "property.approved" : "property.rejected", id, reason);
        store.Notify(p.OwnerId, approved ? "listing_approved" : "listing_rejected", id);
        await store.Save(ct);
        await tx.Commit(ct);
    }

    public Task<Page<KycDto>> Kyc(KycStatus? status, PageRequest page, CancellationToken ct)
    {
        RequireAdmin();
        var q = store.Query<KycVerification>();
        if (status.HasValue)
            q = q.Where(k => k.Status == status);
        return store.Page(
            q.OrderBy(k => k.CreatedAt)
                .ThenBy(k => k.Id)
                .Select(k => new KycDto(k.Id, k.UserId, k.Provider, k.Status, k.UpdatedAt)),
            page,
            ct
        );
    }

    public async Task ReviewKyc(Guid id, ReviewRequest r, CancellationToken ct)
    {
        RequireAdmin();
        await using var tx = await store.Begin("kyc-review:" + id, ct);
        var k = await store.Required(store.Query<KycVerification>().Where(k => k.Id == id), ct);
        k.Status = r.Approved ? KycStatus.Verified : KycStatus.Failed;
        k.ProviderCompleted = true;
        k.ReviewReason = r.Reason;
        store.Audit(user.Id, "kyc.reviewed", id, r.Reason);
        store.Notify(k.UserId, "kyc_updated", id);
        await store.Save(ct);
        await tx.Commit(ct);
    }

    public Task<Page<DocumentDto>> Documents(
        ReviewStatus? status,
        PageRequest page,
        CancellationToken ct
    )
    {
        RequireAdmin();
        var q = store.Query<PropertyDocument>();
        if (status.HasValue)
            q = q.Where(d => d.Status == status);
        return store.Page(
            q.OrderBy(d => d.CreatedAt)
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

    public async Task ReviewDocument(Guid id, ReviewRequest r, CancellationToken ct)
    {
        RequireAdmin();
        var d = await store.Required(store.Query<PropertyDocument>().Where(d => d.Id == id), ct);
        d.Status = r.Approved ? ReviewStatus.Approved : ReviewStatus.Rejected;
        d.ReviewReason = r.Reason;
        store.Audit(user.Id, "document.reviewed", id, r.Reason);
        var owner = await store.Required(
            store.Query<Property>().Where(p => p.Id == d.PropertyId),
            ct
        );
        store.Notify(owner.OwnerId, "document_reviewed", d.Id);
        await store.Save(ct);
    }

    public Task<Page<ReportDto>> Reports(PageRequest page, CancellationToken ct)
    {
        RequireAdmin();
        return store.Page(
            store
                .Query<Report>()
                .OrderBy(r => r.Resolved)
                .ThenBy(r => r.CreatedAt)
                .ThenBy(r => r.Id)
                .Select(r => new ReportDto(
                    r.Id,
                    r.PropertyId,
                    r.UserId,
                    r.Reason,
                    r.Resolved,
                    r.Resolution
                )),
            page,
            ct
        );
    }

    public async Task Resolve(Guid id, string reason, CancellationToken ct)
    {
        RequireAdmin();
        var r = await store.Required(store.Query<Report>().Where(r => r.Id == id), ct);
        r.Resolved = true;
        r.Resolution = reason;
        store.Audit(user.Id, "report.resolved", id, reason);
        await store.Save(ct);
    }

    public async Task<PackageDto> Package(Guid? id, PackageRequest r, CancellationToken ct)
    {
        RequireAdmin();
        if (!Enum.IsDefined(r.Kind) || !options.Currencies.Contains(r.Currency))
            throw new ApiException(400, "Invalid promotion kind or currency.");
        var p = id.HasValue
            ? await store.Required(store.Query<PromotionPackage>().Where(p => p.Id == id), ct)
            : new PromotionPackage();
        p.Name = r.Name;
        p.Kind = r.Kind;
        p.AmountMinor = r.AmountMinor;
        p.Currency = r.Currency;
        p.DurationDays = r.DurationDays;
        p.Active = r.Active;
        if (!id.HasValue)
            store.Add(p);
        store.Audit(user.Id, "package.saved", p.Id, "Promotion package configuration updated");
        await store.Save(ct);
        return PaymentService.Dto(p);
    }

    public Task<Page<PackageDto>> Packages(PageRequest page, CancellationToken ct)
    {
        RequireAdmin();
        return store.Page(
            store
                .Query<PromotionPackage>()
                .OrderBy(p => p.Name)
                .ThenBy(p => p.Id)
                .Select(p => new PackageDto(
                    p.Id,
                    p.Name,
                    p.Kind,
                    p.AmountMinor,
                    p.Currency,
                    p.DurationDays,
                    p.Active
                )),
            page,
            ct
        );
    }

    public Task<Page<PaymentDto>> Payments(PageRequest page, CancellationToken ct)
    {
        RequireAdmin();
        return store.Page(
            store
                .Query<Payment>()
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
    }
}
