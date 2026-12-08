using System.Net;
using System.Net.Http.Json;
using JajaRent.Application;
using JajaRent.Domain;
using JajaRent.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JajaRent.IntegrationTests;

[Collection("API")]
public sealed class DeliveryTests(ApiFixture f)
{
    [Fact]
    public async Task Push_failure_retries_without_losing_or_duplicating_inapp_notification()
    {
        var client = await f.Account("push", "Tenant");
        var user = (await client.GetFromJsonAsync<UserDto>("/api/v1/auth/me", f.Json))!;
        await ApiFixture.AssertSuccess(
            await client.PostAsJsonAsync(
                "/api/v1/me/devices",
                new DeviceRequest("test-installation-id", "android"),
                f.Json
            )
        );
        var outbox = new OutboxEvent
        {
            UserId = user.Id,
            Kind = "test_update",
            TargetId = Guid.NewGuid(),
        };
        f.Push.Enabled = true;
        f.Push.Fail = true;
        try
        {
            using (var scope = f.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.Add(outbox);
                await db.SaveChangesAsync();
                await scope.ServiceProvider.GetRequiredService<OutboxBatch>().Run(default);
                var n = await db.Set<Notification>().SingleAsync(n => n.OutboxId == outbox.Id);
                Assert.Null(n.PushSentAt);
                Assert.Equal(1, n.PushAttempts);
                n.NextPushAt = DateTimeOffset.UtcNow.AddSeconds(-1);
                await db.SaveChangesAsync();
            }
            f.Push.Fail = false;
            using (var scope = f.Services.CreateScope())
            {
                var batch = scope.ServiceProvider.GetRequiredService<OutboxBatch>();
                await batch.Run(default);
                await batch.Run(default);
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var n = await db.Set<Notification>().SingleAsync(n => n.OutboxId == outbox.Id);
                Assert.NotNull(n.PushSentAt);
                Assert.Single(f.Push.Deliveries, id => id == n.Id);
            }
        }
        finally
        {
            f.Push.Enabled = false;
            f.Push.Fail = false;
        }
    }

    [Fact]
    public async Task Device_registration_and_deletion_are_owner_bound()
    {
        var response = await f.Owner.PostAsJsonAsync(
            "/api/v1/me/devices",
            new DeviceRequest("isolated-installation", "ios"),
            f.Json
        );
        await ApiFixture.AssertSuccess(response);
        var id = await response.Content.ReadFromJsonAsync<Guid>();
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await f.Stranger.DeleteAsync($"/api/v1/me/devices/{id}")).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Conflict,
            (
                await f.Stranger.PostAsJsonAsync(
                    "/api/v1/me/devices",
                    new DeviceRequest("isolated-installation", "ios"),
                    f.Json
                )
            ).StatusCode
        );
        await ApiFixture.AssertSuccess(await f.Owner.DeleteAsync($"/api/v1/me/devices/{id}"));
    }

    [Fact]
    public async Task Reordering_uploaded_images_is_transactional_and_admin_changes_are_audited()
    {
        var property = await f.Draft();
        List<Guid> images = [];
        for (var i = 0; i < 2; i++)
        {
            var response = await f.Owner.PostAsJsonAsync(
                $"/api/v1/advertiser/properties/{property}/images/upload-url",
                new UploadRequest("image/png", 42),
                f.Json
            );
            var intent = (await response.Content.ReadFromJsonAsync<UploadDto>(f.Json))!;
            using (var scope = f.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var row = await db.Set<UploadIntent>().SingleAsync(u => u.Id == intent.UploadId);
                f.Storage.Objects[row.StorageKey] = new(42, "image/png", "etag");
            }
            var completed = await f.Owner.PostAsJsonAsync(
                $"/api/v1/advertiser/properties/{property}/images/complete",
                new UploadCompleteRequest(intent.UploadId, i, "view"),
                f.Json
            );
            await ApiFixture.AssertSuccess(completed);
            images.Add(await completed.Content.ReadFromJsonAsync<Guid>());
        }
        images.Reverse();
        await ApiFixture.AssertSuccess(
            await f.Owner.PatchAsJsonAsync(
                $"/api/v1/advertiser/properties/{property}/images/order",
                new ImageOrderRequest(images.ToArray()),
                f.Json
            )
        );
        var result = await f.Owner.GetFromJsonAsync<List<ImageDto>>(
            $"/api/v1/advertiser/properties/{property}/images",
            f.Json
        );
        Assert.Equal(images, result!.Select(i => i.Id));
        await ApiFixture.AssertSuccess(
            await f.Owner.PostAsync($"/api/v1/advertiser/properties/{property}/submit", null)
        );
        await ApiFixture.AssertSuccess(
            await f.Admin.PostAsJsonAsync(
                $"/api/v1/admin/properties/{property}/reject",
                new ReasonRequest("Needs correction"),
                f.Json
            )
        );
        using var scope2 = f.Services.CreateScope();
        Assert.True(
            await scope2
                .ServiceProvider.GetRequiredService<AppDbContext>()
                .Set<AdminAuditLog>()
                .AnyAsync(a => a.TargetId == property && a.Action == "property.rejected")
        );
    }
}
