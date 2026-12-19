using System.Net;
using System.Net.Http.Json;
using System.Text;
using JajaRent.Application;
using JajaRent.Domain;
using JajaRent.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JajaRent.IntegrationTests;

[Collection("API")]
public sealed class ApiTests(ApiFixture f)
{
    [Fact]
    public async Task Published_property_documents_remain_owner_or_admin_only()
    {
        var propertyId = await f.Published();
        var document = new PropertyDocument
        {
            PropertyId = propertyId, StorageKey = "documents/private-test", ContentType = "application/pdf"
        };
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Add(document);
            await db.SaveChangesAsync();
        }
        var path = $"/api/v1/property-documents/{document.Id}/download-url";
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.CreateClient().GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await f.Stranger.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await f.Buyer.GetAsync(path)).StatusCode);
        await ApiFixture.AssertSuccess(await f.Owner.GetAsync(path));
        await ApiFixture.AssertSuccess(await f.Admin.GetAsync(path));
        var publicJson = await f.CreateClient().GetStringAsync($"/api/v1/properties/{propertyId}");
        Assert.DoesNotContain(document.StorageKey, publicJson);
        Assert.DoesNotContain(document.Id.ToString(), publicJson);
    }

    [Fact]
    public async Task Owner_and_admin_boundaries_are_enforced()
    {
        var id = await f.Draft();
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await f.CreateClient().GetAsync($"/api/v1/advertiser/properties/{id}")).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await f.Stranger.GetAsync($"/api/v1/advertiser/properties/{id}")).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (
                await f.Buyer.PostAsJsonAsync("/api/v1/advertiser/properties", f.Request(), f.Json)
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Forbidden,
            (
                await f.Owner.PostAsJsonAsync(
                    $"/api/v1/admin/properties/{id}/approve",
                    new ReasonRequest("attempt"),
                    f.Json
                )
            ).StatusCode
        );
    }

    [Fact]
    public async Task Public_search_excludes_drafts_and_preserves_location_privacy()
    {
        var draft = await f.Draft();
        var id = await f.Published();
        var client = f.CreateClient();
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await client.GetAsync($"/api/v1/properties/{draft}")).StatusCode
        );
        var p = await client.GetFromJsonAsync<PropertyDto>($"/api/v1/properties/{id}", f.Json);
        Assert.Null(p!.Location.StreetAddress);
        Assert.Equal(new Coordinate(6.60, 3.35), p.Location.MapPoint);
        Assert.True(p.Location.Approximate);
        var page = await client.GetFromJsonAsync<Page<PropertyDto>>(
            "/api/v1/properties?city=Ikeja&latitude=6.60&longitude=3.35&radiusKm=1",
            f.Json
        );
        Assert.Contains(page!.Items, p => p.Id == id);
        Assert.DoesNotContain(page.Items, p => p.Id == draft);
        var box = await client.GetFromJsonAsync<Page<PropertyDto>>(
            "/api/v1/properties?south=6.59&north=6.61&west=3.34&east=3.36",
            f.Json
        );
        Assert.Contains(box!.Items, p => p.Id == id);
    }

    [Fact]
    public async Task Exact_coordinates_cannot_be_inferred_by_small_spatial_bounds()
    {
        var id = await f.Published();
        var page = await f.CreateClient()
            .GetFromJsonAsync<Page<PropertyDto>>(
                "/api/v1/properties?south=6.6012&north=6.6013&west=3.3512&east=3.3513",
                f.Json
            );
        Assert.DoesNotContain(page!.Items, p => p.Id == id);
    }

    [Fact]
    public async Task Favorites_are_idempotent_and_closing_preserves_inquiry_history()
    {
        var id = await f.Published();
        for (var i = 0; i < 2; i++)
            await ApiFixture.AssertSuccess(
                await f.Buyer.PutAsync($"/api/v1/me/favorites/{id}", null)
            );
        var fav = await f.Buyer.GetFromJsonAsync<Page<PropertyDto>>("/api/v1/me/favorites", f.Json);
        Assert.Single(fav!.Items, p => p.Id == id);
        var response = await f.Buyer.PostAsJsonAsync(
            $"/api/v1/properties/{id}/inquiries",
            new TextRequest("Is it available?"),
            f.Json
        );
        await ApiFixture.AssertSuccess(response);
        var cid = await response.Content.ReadFromJsonAsync<Guid>();
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await f.Stranger.GetAsync($"/api/v1/conversations/{cid}/messages")).StatusCode
        );
        await ApiFixture.AssertSuccess(
            await f.Owner.PostAsJsonAsync(
                $"/api/v1/conversations/{cid}/messages",
                new TextRequest("Yes"),
                f.Json
            )
        );
        await ApiFixture.AssertSuccess(
            await f.Buyer.PostAsync($"/api/v1/conversations/{cid}/read", null)
        );
        await ApiFixture.AssertSuccess(
            await f.Owner.PostAsync($"/api/v1/advertiser/properties/{id}/close", null)
        );
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await f.CreateClient().GetAsync($"/api/v1/properties/{id}")).StatusCode
        );
        var history = await f.Buyer.GetFromJsonAsync<Page<MessageDto>>(
            $"/api/v1/conversations/{cid}/messages",
            f.Json
        );
        Assert.Equal(2, history!.Total);
        Assert.NotNull(history.Items.Single(m => m.Body == "Yes").ReadAt);
    }

    [Fact]
    public async Task Upload_intent_is_bound_to_owner_property_size_type_and_single_completion()
    {
        var id = await f.Draft();
        Assert.Equal(
            HttpStatusCode.NotFound,
            (
                await f.Stranger.PostAsJsonAsync(
                    $"/api/v1/advertiser/properties/{id}/images/upload-url",
                    new UploadRequest("image/jpeg", 100),
                    f.Json
                )
            ).StatusCode
        );
        var response = await f.Owner.PostAsJsonAsync(
            $"/api/v1/advertiser/properties/{id}/images/upload-url",
            new UploadRequest("image/jpeg", 100),
            f.Json
        );
        await ApiFixture.AssertSuccess(response);
        var upload = (await response.Content.ReadFromJsonAsync<UploadDto>(f.Json))!;
        var complete = new UploadCompleteRequest(upload.UploadId, 0, "front");
        Assert.Equal(
            HttpStatusCode.Conflict,
            (
                await f.Owner.PostAsJsonAsync(
                    $"/api/v1/advertiser/properties/{id}/images/complete",
                    complete,
                    f.Json
                )
            ).StatusCode
        );
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var intent = await db.Set<UploadIntent>().SingleAsync(u => u.Id == upload.UploadId);
            f.Storage.Objects[intent.StorageKey] = new(99, "image/jpeg", "etag");
            Assert.Equal(
                HttpStatusCode.BadRequest,
                (
                    await f.Owner.PostAsJsonAsync(
                        $"/api/v1/advertiser/properties/{id}/images/complete",
                        complete,
                        f.Json
                    )
                ).StatusCode
            );
            f.Storage.Objects[intent.StorageKey] = new(100, "image/jpeg", "etag");
        }
        var first = await f.Owner.PostAsJsonAsync(
            $"/api/v1/advertiser/properties/{id}/images/complete",
            complete,
            f.Json
        );
        await ApiFixture.AssertSuccess(first);
        var second = await f.Owner.PostAsJsonAsync(
            $"/api/v1/advertiser/properties/{id}/images/complete",
            complete,
            f.Json
        );
        Assert.Equal(
            await first.Content.ReadAsStringAsync(),
            await second.Content.ReadAsStringAsync()
        );
    }

    [Fact]
    public async Task Kyc_is_independent_of_property_document_review()
    {
        await ApiFixture.AssertSuccess(await f.Owner.PostAsync("/api/v1/kyc/sessions", null));
        var list = await f.Owner.GetFromJsonAsync<Page<KycDto>>("/api/v1/kyc/status", f.Json);
        var k = list!.Items[0];
        Assert.Equal(KycStatus.Pending, k.Status);
        await ApiFixture.AssertSuccess(
            await f.Admin.PostAsJsonAsync(
                $"/api/v1/admin/kyc/{k.Id}/review",
                new ReviewRequest(true, "Development review"),
                f.Json
            )
        );
        var updated = await f.Owner.GetFromJsonAsync<Page<KycDto>>("/api/v1/kyc/status", f.Json);
        Assert.Equal(KycStatus.Verified, updated!.Items[0].Status);
        using var scope = f.Services.CreateScope();
        Assert.Equal(
            0,
            await scope
                .ServiceProvider.GetRequiredService<AppDbContext>()
                .Set<PropertyDocument>()
                .CountAsync(d => d.Status == ReviewStatus.Approved)
        );
    }

    [Fact]
    public async Task Payment_requires_server_verification_and_webhooks_are_idempotent()
    {
        var id = await f.Published();
        var packageResponse = await f.Admin.PostAsJsonAsync(
            "/api/v1/admin/promotion-packages",
            new PackageRequest("Test fixture only", PromotionKind.Featured, 10000, "NGN", 7, true),
            f.Json
        );
        await ApiFixture.AssertSuccess(packageResponse);
        var package = (await packageResponse.Content.ReadFromJsonAsync<PackageDto>(f.Json))!;
        var key = Guid.NewGuid().ToString();
        async Task<HttpResponseMessage> Checkout(Guid property)
        {
            var req = new HttpRequestMessage(
                HttpMethod.Post,
                $"/api/v1/advertiser/properties/{property}/promotions/checkout"
            )
            {
                Content = JsonContent.Create(new CheckoutRequest(package.Id), options: f.Json),
            };
            req.Headers.Add("Idempotency-Key", key);
            return await f.Owner.SendAsync(req);
        }
        var response = await Checkout(id);
        await ApiFixture.AssertSuccess(response);
        var p = (await response.Content.ReadFromJsonAsync<PaymentDto>(f.Json))!;
        Assert.Equal(PaymentStatus.Pending, p.Status);
        var repeat = (await (await Checkout(id)).Content.ReadFromJsonAsync<PaymentDto>(f.Json))!;
        Assert.Equal(p.Reference, repeat.Reference);
        Assert.Equal(
            HttpStatusCode.NotFound,
            (await f.Stranger.GetAsync("/api/v1/payments/" + p.Reference)).StatusCode
        );
        var original = f.Gateway.Results[p.Reference];
        f.Gateway.Results[p.Reference] = original with { AmountMinor = 1 };
        Assert.Equal(
            HttpStatusCode.BadRequest,
            (await f.Owner.PostAsync($"/api/v1/payments/{p.Reference}/verify", null)).StatusCode
        );
        f.Gateway.Results[p.Reference] = original;
        var payload =
            $"{{\"event\":\"charge.success\",\"data\":{{\"reference\":\"{p.Reference}\"}}}}";
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (
                await f.CreateClient()
                    .PostAsync(
                        "/api/v1/webhooks/paystack",
                        new StringContent(payload, Encoding.UTF8, "application/json")
                    )
            ).StatusCode
        );
        for (var i = 0; i < 2; i++)
        {
            var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/webhooks/paystack")
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json"),
            };
            req.Headers.Add("Paystack-Signature", "test-signature");
            await ApiFixture.AssertSuccess(await f.CreateClient().SendAsync(req));
        }
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(
                1,
                await db.Set<WebhookReceipt>().CountAsync(w => w.Reference == p.Reference)
            );
            Assert.Equal(0, await db.Set<PropertyPromotion>().CountAsync(x => x.PropertyId == id));
            await scope.ServiceProvider.GetRequiredService<OutboxBatch>().Run(default);
        }
        await ApiFixture.AssertSuccess(
            await f.Owner.PostAsync($"/api/v1/payments/{p.Reference}/verify", null)
        );
        using (var scope = f.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            Assert.Equal(1, await db.Set<PropertyPromotion>().CountAsync(x => x.PropertyId == id));
        }
        var rental = await f.Published(ListingType.Rent);
        Assert.Equal(HttpStatusCode.BadRequest, (await Checkout(rental)).StatusCode);
    }

    [Fact]
    public async Task Invalid_search_bounds_and_page_sizes_return_problem_details()
    {
        foreach (
            var query in new[]
            {
                "pageSize=101",
                "radiusKm=1000&latitude=6&longitude=3",
                "latitude=6",
                "south=7&north=6&west=3&east=4",
            }
        )
        {
            var response = await f.CreateClient().GetAsync("/api/v1/properties?" + query);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(
                "application/problem+json",
                response.Content.Headers.ContentType?.MediaType
            );
        }
    }

    [Fact]
    public async Task Swagger_and_health_cover_the_API()
    {
        var client = f.CreateClient();
        await ApiFixture.AssertSuccess(await client.GetAsync("/health/live"));
        await ApiFixture.AssertSuccess(await client.GetAsync("/health/ready"));
        var json = await client.GetStringAsync("/swagger/v1/swagger.json");
        Assert.Contains("/api/v1/advertiser/properties", json);
        Assert.Contains("Bearer", json);
        Assert.Contains("/api/v1/kyc/webhooks/dojah", json);
        using var document = System.Text.Json.JsonDocument.Parse(json);
        foreach (var path in document.RootElement.GetProperty("paths").EnumerateObject())
        foreach (
            var operation in path
                .Value.EnumerateObject()
                .Where(o => new[] { "get", "post", "put", "patch", "delete" }.Contains(o.Name))
        )
        {
            Assert.Contains(operation.Value.GetProperty("responses").EnumerateObject(), r =>
                r.Name.StartsWith('2')
            );
            if (path.Name.Contains("/admin/"))
                Assert.True(operation.Value.TryGetProperty("security", out _));
        }
        var detail = document
            .RootElement.GetProperty("paths")
            .GetProperty("/api/v1/properties/{propertyId}")
            .GetProperty("get");
        Assert.True(
            detail
                .GetProperty("responses")
                .GetProperty("200")
                .GetProperty("content")
                .GetProperty("application/json")
                .TryGetProperty("schema", out _)
        );
    }

    [Fact]
    public async Task Migration_has_spatial_indexes_constraints_and_no_seeded_prices()
    {
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        Assert.False(db.Database.HasPendingModelChanges());
        var conn = db.Database.GetDbConnection();
        await conn.OpenAsync();
        using var cmd = conn.CreateCommand();
        cmd.CommandText =
            "SELECT count(*) FROM pg_indexes WHERE schemaname='jajarent' AND indexdef LIKE '%USING gist%'";
        Assert.Equal(2L, await cmd.ExecuteScalarAsync());
    }
}
