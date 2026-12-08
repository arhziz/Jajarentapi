using FirebaseAdmin;
using FirebaseAdmin.Messaging;
using Google.Apis.Auth.OAuth2;
using JajaRent.Application;

namespace JajaRent.Infrastructure;

public sealed class PushOptions
{
    public bool Enabled { get; set; }
    public string ProjectId { get; set; } = "";
}

public sealed class FirebasePushProvider(PushOptions options) : IPushProvider, IDisposable
{
    private FirebaseApp? app;
    private readonly SemaphoreSlim gate = new(1, 1);
    public bool Enabled => options.Enabled;

    public async Task<bool> Send(
        string token,
        Guid deliveryId,
        string kind,
        Guid targetId,
        CancellationToken ct
    )
    {
        if (!Enabled)
            throw new InvalidOperationException("Push delivery is disabled.");
        await gate.WaitAsync(ct);
        try
        {
            app ??= FirebaseApp.Create(
                new AppOptions
                {
                    Credential = await GoogleCredential.GetApplicationDefaultAsync(ct),
                    ProjectId = options.ProjectId,
                },
                "jajarent"
            );
        }
        finally
        {
            gate.Release();
        }
        try
        {
            await FirebaseMessaging
                .GetMessaging(app)
                .SendAsync(
                    new FirebaseAdmin.Messaging.Message
                    {
                        Fid = token,
                        Notification = new()
                        {
                            Title = "JajaRent",
                            Body = "You have a new update.",
                        },
                        Data = new Dictionary<string, string>
                        {
                            { "deliveryId", deliveryId.ToString() },
                            { "kind", kind },
                            { "targetId", targetId.ToString() },
                        },
                    },
                    ct
                );
            return true;
        }
        catch (FirebaseMessagingException e)
            when (e.MessagingErrorCode == MessagingErrorCode.Unregistered)
        {
            return false;
        }
    }

    public void Dispose()
    {
        app?.Delete();
        gate.Dispose();
    }
}
