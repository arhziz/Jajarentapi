using System.Net;
using System.Net.Http.Json;
using JajaRent.Application;
using JajaRent.Domain;
using JajaRent.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JajaRent.IntegrationTests;

[Collection("API")]
public sealed class BookingTests(ApiFixture f)
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Inspection_payment_is_scoped_verified_and_fulfilled_once(bool expired)
    {
        var terms = new InspectionSettings { Fee = 5000, Currency = "NGN", Rules = "Meet at reception." };
        var draft = await f.Owner.PostAsJsonAsync("/api/v1/advertiser/properties", f.Request() with { Inspection = terms }, f.Json);
        await ApiFixture.AssertSuccess(draft);
        var property = (await draft.Content.ReadFromJsonAsync<PropertyDto>(f.Json))!;
        Assert.True(property.InspectionAvailable);
        await ApiFixture.AssertSuccess(await f.Owner.PostAsync($"/api/v1/advertiser/properties/{property.Id}/submit", null));
        await ApiFixture.AssertSuccess(await f.Admin.PostAsJsonAsync($"/api/v1/admin/properties/{property.Id}/approve", new ReasonRequest("Reviewed"), f.Json));
        var scheduled = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(2), TimeSpan.Zero);
        async Task<HttpResponseMessage> Request(string key)
        {
            using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/properties/{property.Id}/inspections")
            { Content = JsonContent.Create(new InspectionRequest(scheduled)) };
            req.Headers.Add("Idempotency-Key",key);
            return await f.Buyer.SendAsync(req);
        }
        var key = Guid.NewGuid().ToString();
        var created = await Request(key);
        await ApiFixture.AssertSuccess(created);
        var b = (await created.Content.ReadFromJsonAsync<BookingDto>(f.Json))!;
        Assert.Equal(b.Id,(await (await Request(key)).Content.ReadFromJsonAsync<BookingDto>(f.Json))!.Id);
        Assert.Equal(HttpStatusCode.Conflict,(await Request(Guid.NewGuid().ToString())).StatusCode);
        var checkout = $"/api/v1/me/inspections/{b.Id}/checkout";
        Assert.Equal(HttpStatusCode.Conflict,(await f.Buyer.PostAsync(checkout,null)).StatusCode);
        var accept = $"/api/v1/advertiser/inspections/{b.Id}/accept";
        Assert.Equal(HttpStatusCode.NotFound,(await f.Stranger.PostAsync(accept,null)).StatusCode);
        await ApiFixture.AssertSuccess(await f.Owner.PostAsync(accept,null));
        var payment = await f.Buyer.PostAsync(checkout,null);
        await ApiFixture.AssertSuccess(payment);
        var reference = (await payment.Content.ReadFromJsonAsync<InspectionCheckout>())!.Reference;
        await ApiFixture.AssertSuccess(await f.Buyer.PostAsync(checkout,null));
        using var scope = f.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (expired)
            await db.Set<InspectionBooking>().Where(x => x.Id == b.Id).ExecuteUpdateAsync(u => u.SetProperty(x=>x.ExpiresAt,DateTimeOffset.UtcNow.AddMinutes(-1)));
        for (var i=0;i<2;i++)
        {
            using var webhook = new HttpRequestMessage(HttpMethod.Post,"/api/v1/webhooks/paystack") {
                Content = JsonContent.Create(new { @event = "charge.success", data = new { reference } }) };
            webhook.Headers.Add("Paystack-Signature","test-signature");
            await ApiFixture.AssertSuccess(await f.CreateClient().SendAsync(webhook));
            await scope.ServiceProvider.GetRequiredService<OutboxBatch>().Run(default);
        }
        Assert.Equal(expired ? BookingStatus.PaymentReview : BookingStatus.Confirmed,
            await db.Set<InspectionBooking>().Where(x=>x.Id==b.Id).Select(x=>x.Status).SingleAsync());
        Assert.Equal(2,await db.Set<OutboxEvent>().CountAsync(x=>x.TargetId==b.Id && x.Kind==(expired ? "inspection_payment_review":"inspection_paid")));
    }
}
