using System.Security.Cryptography;
using JajaRent.Domain;

namespace JajaRent.Application;

public sealed class KycService(IStore store, ICurrentUser user, IKycProvider provider)
{
    public async Task<KycSessionDto> Start(CancellationToken ct)
    {
        await using var tx = await store.Begin("kyc:" + user.Id, ct);
        var existing = await store.First(
            store
                .Query<KycVerification>()
                .Where(k =>
                    k.UserId == user.Id
                    && k.Status == KycStatus.Pending
                    && k.Provider == provider.Name
                )
                .OrderByDescending(k => k.CreatedAt),
            ct
        );
        if (existing != null)
            return provider.CreateSession(existing.ProviderReference);
        var k = new KycVerification
        {
            UserId = user.Id,
            Provider = provider.Name,
            ProviderReference = "jr_" + Guid.NewGuid().ToString("N"),
        };
        var session = provider.CreateSession(k.ProviderReference);
        store.Add(k);
        await store.Save(ct);
        await tx.Commit(ct);
        return session;
    }

    public Task<Page<KycDto>> Status(PageRequest page, CancellationToken ct) =>
        store.Page(
            store
                .Query<KycVerification>()
                .Where(k => k.UserId == user.Id)
                .OrderByDescending(k => k.CreatedAt)
                .ThenBy(k => k.Id)
                .Select(k => new KycDto(k.Id, k.UserId, k.Provider, k.Status, k.UpdatedAt)),
            page,
            ct
        );

    public async Task Receive(byte[] body, string signature, CancellationToken ct)
    {
        if (provider.Name != "dojah" || !provider.ValidateWebhook(body, signature))
            throw new ApiException(401, "Invalid webhook signature.");
        var outcome = provider.ReadOutcome(body);
        var key = Convert.ToHexString(SHA256.HashData(body));
        await using var tx = await store.Begin("kyc-reference:" + outcome.Reference, ct);
        if (
            await store.Count(
                store
                    .Query<WebhookReceipt>()
                    .Where(w => w.Provider == "dojah" && w.EventKey == key),
                ct
            ) > 0
        )
            return;
        var k = await store.First(
            store
                .Query<KycVerification>()
                .Where(k => k.ProviderReference == outcome.Reference && k.Provider == "dojah"),
            ct
        );
        if (k == null)
            throw new ApiException(404, "Verification session not found.");
        if (!k.ProviderCompleted)
        {
            k.Status = outcome.Status;
            k.ProviderCompleted = outcome.Terminal;
            store.Notify(k.UserId, "kyc_updated", k.Id);
        }
        // No identity payload, document links or government identifiers are retained.
        store.Add(
            new WebhookReceipt
            {
                Provider = "dojah",
                EventKey = key,
                Reference = outcome.Reference,
                ProcessedAt = DateTimeOffset.UtcNow,
            }
        );
        await store.Save(ct);
        await tx.Commit(ct);
    }
}
