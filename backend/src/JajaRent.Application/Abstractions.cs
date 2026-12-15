using JajaRent.Domain;

namespace JajaRent.Application;

public sealed class ApiException(int status, string message) : Exception(message)
{
    public int Status { get; } = status;
}

public interface ITransaction : IAsyncDisposable
{
    Task Commit(CancellationToken ct);
}

public interface IStore
{
    IQueryable<T> Query<T>()
        where T : class;
    Task<List<T>> List<T>(IQueryable<T> query, CancellationToken ct);
    Task<T?> First<T>(IQueryable<T> query, CancellationToken ct);
    Task<int> Count<T>(IQueryable<T> query, CancellationToken ct);
    void Add<T>(T entity)
        where T : class;
    void Remove<T>(T entity)
        where T : class;
    Task Save(CancellationToken ct);
    Task<ITransaction> Begin(string resource, CancellationToken ct);
}

public interface ICurrentUser
{
    Guid Id { get; }
    bool IsAdmin { get; }
}

public interface IIdentityService
{
    Task<UserDto> Register(RegisterRequest request, CancellationToken ct);
    Task<TokenPair> Login(LoginRequest request, CancellationToken ct);
    Task<TokenPair> Refresh(string token, CancellationToken ct);
    Task Logout(string token, CancellationToken ct);
    Task<UserDto> Get(Guid id, CancellationToken ct);
    Task Forgot(string identifier, CancellationToken ct);
    Task Reset(ResetPasswordRequest request, CancellationToken ct);
    Task StartVerification(Guid id, string channel, CancellationToken ct);
    Task ConfirmVerification(Guid id, VerificationRequest request, CancellationToken ct);
    Task<Page<UserDto>> Users(string? search, PageRequest page, CancellationToken ct);
    Task Suspend(Guid actor, Guid id, bool suspended, string reason, CancellationToken ct);
}

public interface IPushProvider
{
    bool Enabled { get; }
    Task<bool> Send(
        string token,
        Guid deliveryId,
        string kind,
        Guid targetId,
        CancellationToken ct
    );
}

public interface IAccountDelivery
{
    Task Send(
        string channel,
        string destination,
        string purpose,
        string code,
        CancellationToken ct
    );
}

public interface IImageStorageService
{
    Task<string> CreateUploadUrl(
        string key,
        string contentType,
        bool document,
        DateTimeOffset expiresAt,
        CancellationToken ct
    );
    Task<StoredObject?> Inspect(string key, bool document, CancellationToken ct);
    Task<string> FinalizeUpload(string key, bool document, string etag, CancellationToken ct);
    Task PublishImage(string key, CancellationToken ct);
    Task<string> PrivateUrl(string key, CancellationToken ct);
    string PublicUrl(string key);
}

public record StoredObject(long Size, string ContentType, string ETag);

public interface IPaymentGateway
{
    Task<string> Initialize(ICheckoutCharge payment, CancellationToken ct);
    Task<VerifiedPayment> Verify(string reference, CancellationToken ct);
    bool ValidateWebhook(byte[] body, string signature, string legacySignature);
}

public record VerifiedPayment(
    string Reference,
    long AmountMinor,
    string Currency,
    string Email,
    bool Successful
);

public interface IKycProvider
{
    string Name { get; }
    KycSessionDto CreateSession(string reference);
    bool ValidateWebhook(byte[] body, string signature);
    KycOutcome ReadOutcome(byte[] body);
}

public record KycOutcome(string Reference, KycStatus Status, bool Terminal);

public interface ISearchIndex
{
    IQueryable<Property> ApplySpatial(IQueryable<Property> query, SearchRequest request);
}

public sealed class ProductOptions
{
    public bool PolicyConfirmed { get; set; }
    public string[] KycRequiredRoles { get; set; } = [];
    public bool OwnershipDocumentsRequired { get; set; }
    public string[] PropertyTypes { get; set; } = [];
    public string[] Currencies { get; set; } = ["NGN"];
    public bool PaymentsEnabled { get; set; }
    public int PromotionExpiryReminderHours { get; set; } = 24;
}

public static class StoreExtensions
{
    public static async Task<T> Required<T>(
        this IStore store,
        IQueryable<T> query,
        CancellationToken ct
    )
        where T : class =>
        await store.First(query, ct) ?? throw new ApiException(404, "Resource not found.");

    public static async Task<Page<T>> Page<T>(
        this IStore store,
        IQueryable<T> query,
        PageRequest page,
        CancellationToken ct
    ) =>
        new(
            await store.List(query.Skip(page.Skip).Take(page.PageSize), ct),
            await store.Count(query, ct),
            page.PageNumber,
            page.PageSize
        );

    public static void Notify(this IStore store, Guid user, string kind, Guid target) =>
        store.Add(
            new OutboxEvent
            {
                UserId = user,
                Kind = kind,
                TargetId = target,
            }
        );

    public static void Audit(
        this IStore store,
        Guid actor,
        string action,
        Guid target,
        string reason
    ) =>
        store.Add(
            new AdminAuditLog
            {
                ActorId = actor,
                Action = action,
                TargetId = target,
                Reason = reason,
            }
        );
}
