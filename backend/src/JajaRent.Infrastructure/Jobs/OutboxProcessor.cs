using JajaRent.Application;
using JajaRent.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace JajaRent.Infrastructure;

public sealed class OutboxProcessor(IServiceScopeFactory scopes, ILogger<OutboxProcessor> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<OutboxBatch>().Run(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception e)
            {
                logger.LogError("Outbox batch failed ({ErrorType}); retrying", e.GetType().Name);
            }
        }
    }
}

public sealed class OutboxBatch(
    AppDbContext db,
    IImageStorageService storage,
    PaymentService payments,
    BookingService bookings,
    ProductOptions options,
    IPushProvider push,
    ILogger<OutboxBatch> logger
)
{
    public async Task Run(CancellationToken ct)
    {
        await DeliverInApp(ct);
        await ScheduleExpiry(ct);
        if (push.Enabled)
            await DeliverPush(ct);
        await ProcessPayments(ct);
        await bookings.ExpireDue(ct);
    }

    private async Task DeliverInApp(CancellationToken ct)
    {
        for (var i = 0; i < 50; i++)
        {
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var events = await db.Set<OutboxEvent>()
                .FromSqlRaw(
                    "SELECT * FROM jajarent.\"OutboxEvent\" WHERE \"ProcessedAt\" IS NULL AND \"AvailableAt\" <= now() ORDER BY \"CreatedAt\" LIMIT 1 FOR UPDATE SKIP LOCKED"
                )
                .ToListAsync(ct);
            if (events.Count == 0)
                break;
            var e = events[0];
            try
            {
                if (e.Kind == "listing_approved")
                {
                    var property = await db.Set<Property>()
                        .FirstOrDefaultAsync(p => p.Id == e.TargetId, ct);
                    if (property?.Status == PropertyStatus.Published)
                        foreach (var image in property.Images)
                            await storage.PublishImage(image.StorageKey, ct);
                }
                db.Add(
                    new Notification
                    {
                        UserId = e.UserId,
                        Kind = e.Kind,
                        TargetId = e.TargetId,
                        OutboxId = e.Id,
                    }
                );
                e.ProcessedAt = DateTimeOffset.UtcNow;
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (Exception error) when (error is not OperationCanceledException)
            {
                await tx.RollbackAsync(ct);
                await tx.DisposeAsync();
                db.ChangeTracker.Clear();
                await db.Set<OutboxEvent>()
                    .Where(x => x.Id == e.Id)
                    .ExecuteUpdateAsync(
                        u => u.SetProperty(x => x.AvailableAt, DateTimeOffset.UtcNow.AddMinutes(1)),
                        ct
                    );
                logger.LogWarning(
                    "Notification {EventId} deferred after {ErrorType}",
                    e.Id,
                    error.GetType().Name
                );
            }
            db.ChangeTracker.Clear();
        }
    }

    private async Task ScheduleExpiry(CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var horizon = DateTimeOffset.UtcNow.AddHours(options.PromotionExpiryReminderHours);
        var rows = await db.Set<PropertyPromotion>()
            .FromSqlInterpolated(
                $"SELECT * FROM jajarent.\"PropertyPromotion\" WHERE NOT \"ExpiryNotified\" AND \"EndsAt\" <= {horizon} LIMIT 50 FOR UPDATE SKIP LOCKED"
            )
            .ToListAsync(ct);
        foreach (var p in rows)
        {
            var owner = await db.Set<Property>()
                .Where(x => x.Id == p.PropertyId)
                .Select(x => x.OwnerId)
                .SingleAsync(ct);
            db.Add(
                new OutboxEvent
                {
                    UserId = owner,
                    Kind = "promotion_expiring",
                    TargetId = p.PropertyId,
                }
            );
            p.ExpiryNotified = true;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }

    private async Task DeliverPush(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var rows = await db.Set<Notification>()
            .AsNoTracking()
            .Where(n => n.PushSentAt == null && n.NextPushAt <= now)
            .OrderBy(n => n.CreatedAt)
            .Take(20)
            .ToListAsync(ct);
        foreach (var n in rows)
        {
            var claimed = await db.Set<Notification>()
                .Where(x => x.Id == n.Id && x.PushSentAt == null && x.NextPushAt <= now)
                .ExecuteUpdateAsync(
                    u =>
                        u.SetProperty(x => x.NextPushAt, now.AddMinutes(5))
                            .SetProperty(x => x.PushAttempts, x => x.PushAttempts + 1),
                    ct
                );
            if (claimed == 0)
                continue;
            try
            {
                var devices = await db.Set<Device>()
                    .Where(d => d.UserId == n.UserId)
                    .ToListAsync(ct);
                // Stable delivery ID lets clients deduplicate at-least-once provider delivery.
                foreach (var device in devices)
                    if (!await push.Send(device.Token, n.Id, n.Kind, n.TargetId, ct))
                        db.Remove(device);
                await db.SaveChangesAsync(ct);
                await db.Set<Notification>()
                    .Where(x => x.Id == n.Id)
                    .ExecuteUpdateAsync(
                        u => u.SetProperty(x => x.PushSentAt, DateTimeOffset.UtcNow),
                        ct
                    );
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning(
                    "Push {NotificationId} deferred after {ErrorType}",
                    n.Id,
                    e.GetType().Name
                );
            }
            db.ChangeTracker.Clear();
        }
    }

    private async Task ProcessPayments(CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        var rows = await db.Set<WebhookReceipt>()
            .AsNoTracking()
            .Where(w => w.Provider == "paystack" && w.ProcessedAt == null && w.AvailableAt <= now)
            .OrderBy(w => w.CreatedAt)
            .Take(20)
            .ToListAsync(ct);
        foreach (var r in rows)
        {
            var claimed = await db.Set<WebhookReceipt>()
                .Where(w => w.Id == r.Id && w.ProcessedAt == null && w.AvailableAt <= now)
                .ExecuteUpdateAsync(
                    u =>
                        u.SetProperty(w => w.AvailableAt, now.AddMinutes(2))
                            .SetProperty(w => w.Attempts, w => w.Attempts + 1),
                    ct
                );
            if (claimed == 0)
                continue;
            try
            {
                if (r.Reference.StartsWith("insp-", StringComparison.Ordinal))
                    await bookings.Verify(r.Reference, ct);
                else
                    await payments.Verify(r.Reference, ct);
                await db.Set<WebhookReceipt>()
                    .Where(w => w.Id == r.Id)
                    .ExecuteUpdateAsync(
                        u => u.SetProperty(w => w.ProcessedAt, DateTimeOffset.UtcNow),
                        ct
                    );
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                logger.LogWarning(
                    "Payment inbox {ReceiptId} deferred after {ErrorType}",
                    r.Id,
                    e.GetType().Name
                );
            }
            db.ChangeTracker.Clear();
        }
    }
}
