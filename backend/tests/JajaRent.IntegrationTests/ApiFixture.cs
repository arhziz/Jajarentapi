using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using JajaRent.Application;
using JajaRent.Domain;
using JajaRent.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace JajaRent.IntegrationTests;

public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string database = "jajarent_test_" + Guid.NewGuid().ToString("N");
    private readonly string server = Environment.GetEnvironmentVariable("JAJARENT_TEST_DATABASE")
        ?? "Host=127.0.0.1;Port=55432;Username=jajarent_test;Database=postgres";
    public readonly TestPush Push = new();
    public readonly TestStorage Storage = new();
    public readonly TestPayments Gateway = new();
    public readonly TestDelivery Delivery = new();
    public readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower) },
    };
    public string Connection =>
        new NpgsqlConnectionStringBuilder(server) { Database = database }.ConnectionString;
    public HttpClient Owner { get; private set; } = null!;
    public HttpClient Buyer { get; private set; } = null!;
    public HttpClient Stranger { get; private set; } = null!;
    public HttpClient Admin { get; private set; } = null!;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("RateLimits:AuthPerMinute", "1000");
        builder.UseSetting("ConnectionStrings:Database", Connection);
        builder.UseSetting(
            "Jwt:SigningKey",
            Convert.ToBase64String(RandomNumberGenerator.GetBytes(48))
        );
        builder.UseSetting("Workers:Enabled", "false");
        builder.UseSetting("Dojah:Mode", "Mock");
        builder.UseSetting("AllowedHosts", "*");
        builder.UseSetting(
            "DataProtection:KeyPath",
            Path.Combine(Path.GetTempPath(), database, "keys")
        );
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IPushProvider>();
            services.AddSingleton<IPushProvider>(Push);
            services.RemoveAll<IImageStorageService>();
            services.AddSingleton<IImageStorageService>(Storage);
            services.RemoveAll<IPaymentGateway>();
            services.AddSingleton<IPaymentGateway>(Gateway);
            services.RemoveAll<IAccountDelivery>();
            services.AddSingleton<IAccountDelivery>(Delivery);
            services.PostConfigure<Microsoft.AspNetCore.RateLimiting.RateLimiterOptions>(o => { });
        });
    }

    public async Task InitializeAsync()
    {
        await using (var conn = new NpgsqlConnection(server))
        {
            await conn.OpenAsync();
            await using var command = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", conn);
            await command.ExecuteNonQueryAsync();
        }
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync();
            await Seed.Run(scope.ServiceProvider);
            scope.ServiceProvider.GetRequiredService<ProductOptions>().PaymentsEnabled = true;
        }
        Owner = await Account("owner", "Seller");
        Buyer = await Account("buyer", "Buyer");
        Stranger = await Account("stranger", "Seller");
        Admin = await Account("admin", "Buyer", true);
    }

    public async Task<HttpClient> Account(string name, string role, bool admin = false)
    {
        var email = name + "@example.com";
        var client = CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/register",
            new RegisterRequest(email, "Strong!Password123", name, null, [role]),
            Json
        );
        await AssertSuccess(response);
        using (var scope = Services.CreateScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var u = (await users.FindByEmailAsync(email))!;
            u.EmailConfirmed = true;
            await users.UpdateAsync(u);
            if (admin)
                await users.AddToRoleAsync(u, Roles.Admin);
        }
        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, "Strong!Password123"),
            Json
        );
        await AssertSuccess(login);
        var token = await login.Content.ReadFromJsonAsync<TokenPair>(Json);
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token!.AccessToken
        );
        return client;
    }

    public async Task<Guid> Draft(HttpClient? client = null, ListingType type = ListingType.Sale)
    {
        var response = await (client ?? Owner).PostAsJsonAsync(
            "/api/v1/advertiser/properties",
            Request(type),
            Json
        );
        await AssertSuccess(response);
        return (await response.Content.ReadFromJsonAsync<PropertyDto>(Json))!.Id;
    }

    public PropertyRequest Request(ListingType type = ListingType.Sale) =>
        new(
            "A lovely property",
            "Detailed property description",
            "Apartment",
            type,
            120000,
            "NGN",
            type == ListingType.Rent ? RentPeriod.Yearly : null,
            2,
            2,
            80,
            new("NG", "Lagos", "Ikeja", "GRA", "42 Private Road", 6.601234, 3.351234, false),
            []
        );

    public async Task<Guid> Published(ListingType type = ListingType.Sale)
    {
        var id = await Draft(type: type);
        await AssertSuccess(
            await Owner.PostAsync($"/api/v1/advertiser/properties/{id}/submit", null)
        );
        await AssertSuccess(
            await Admin.PostAsJsonAsync(
                $"/api/v1/admin/properties/{id}/approve",
                new ReasonRequest("Reviewed"),
                Json
            )
        );
        return id;
    }

    public static async Task AssertSuccess(HttpResponseMessage response) =>
        Assert.True(
            response.IsSuccessStatusCode,
            $"{response.StatusCode}: {await response.Content.ReadAsStringAsync()}"
        );

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        await using var conn = new NpgsqlConnection(server);
        await conn.OpenAsync();
        await using var command = new NpgsqlCommand(
            $"DROP DATABASE IF EXISTS \"{database}\" WITH (FORCE)",
            conn
        );
        await command.ExecuteNonQueryAsync();
    }
}

[CollectionDefinition("API", DisableParallelization = true)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;

public sealed class TestStorage : IImageStorageService
{
    public ConcurrentDictionary<string, StoredObject> Objects { get; } = new();

    public Task<string> CreateUploadUrl(
        string key,
        string type,
        bool document,
        DateTimeOffset expiry,
        CancellationToken ct
    ) => Task.FromResult("https://storage.example/" + key);

    public Task<StoredObject?> Inspect(string key, bool document, CancellationToken ct) =>
        Task.FromResult(Objects.GetValueOrDefault(key));

    public Task<string> FinalizeUpload(
        string key,
        bool document,
        string etag,
        CancellationToken ct
    ) => Task.FromResult((document ? "documents/" : "photos/") + Guid.NewGuid().ToString("N"));

    public Task PublishImage(string key, CancellationToken ct) => Task.CompletedTask;

    public Task<string> PrivateUrl(string key, CancellationToken ct) =>
        Task.FromResult("https://private.example/" + key);

    public string PublicUrl(string key) => "https://media.example/" + key;
}

public sealed class TestPayments : IPaymentGateway
{
    public ConcurrentDictionary<string, VerifiedPayment> Results { get; } = new();

    public Task<string> Initialize(ICheckoutCharge p, CancellationToken ct)
    {
        Results[p.Reference] = new(p.Reference, p.AmountMinor, p.Currency, p.CustomerEmail, true);
        return Task.FromResult("https://checkout.paystack.com/test");
    }

    public Task<VerifiedPayment> Verify(string reference, CancellationToken ct) =>
        Task.FromResult(Results[reference]);

    public bool ValidateWebhook(byte[] body, string signature, string legacy) =>
        signature == "test-signature";
}

public sealed class TestDelivery : IAccountDelivery
{
    public ConcurrentDictionary<string, string> Codes { get; } = new();

    public Task Send(
        string channel,
        string destination,
        string purpose,
        string code,
        CancellationToken ct
    )
    {
        Codes[destination + ":" + purpose] = code;
        return Task.CompletedTask;
    }
}

public sealed class TestPush : IPushProvider
{
    public bool Enabled { get; set; }
    public bool Fail { get; set; }
    public List<Guid> Deliveries { get; } = [];

    public Task<bool> Send(string token, Guid id, string kind, Guid target, CancellationToken ct)
    {
        if (Fail)
            throw new HttpRequestException("Simulated provider failure");
        Deliveries.Add(id);
        return Task.FromResult(true);
    }
}
