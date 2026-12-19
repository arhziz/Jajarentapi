using System.Net;
using JajaRent.Application;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace JajaRent.IntegrationTests;

public sealed class StartupTests
{
    [Theory]
    [InlineData(true, HttpStatusCode.OK)]
    [InlineData(false, HttpStatusCode.NotFound)]
    public async Task Production_starts_with_disabled_providers_and_explicit_swagger(
        bool swagger,
        HttpStatusCode expected
    )
    {
        using var factory = CreateFactory(swagger);
        using var client = factory.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
        Assert.Equal(expected, (await client.GetAsync("/swagger/index.html")).StatusCode);
        Assert.Equal(expected, (await client.GetAsync("/swagger/v1/swagger.json")).StatusCode);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/me/favorites")).StatusCode
        );
        var storage = factory.Services.GetRequiredService<IImageStorageService>();
        var unavailable = await Assert.ThrowsAsync<ApiException>(() =>
            storage.CreateUploadUrl(
                "test",
                "image/jpeg",
                false,
                DateTimeOffset.UtcNow.AddMinutes(1),
                default
            )
        );
        Assert.Equal(503, unavailable.Status);
    }

    [Theory]
    [InlineData("Delivery:Mode", "Pickup")]
    [InlineData("Delivery:Mode", "Smtp")]
    [InlineData("Dojah:Mode", "Mock")]
    [InlineData("R2:Endpoint", "https://example.invalid")]
    public void Production_rejects_development_or_incomplete_enabled_providers(
        string key,
        string value
    )
    {
        using var factory = CreateFactory(true, key, value);
        Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
    }

    [Theory]
    [InlineData(true, 15, true)]
    [InlineData(false, 15, false)]
    [InlineData(true, 0, false)]
    [InlineData(true, 61, false)]
    public void Production_validates_single_bucket_configuration(bool signed, int minutes, bool valid)
    {
        using var factory = CreateFactory(true).WithWebHostBuilder(builder =>
        {
            builder.UseSetting("R2:Endpoint", "https://storage.example");
            builder.UseSetting("R2:AccessKey", "test-access");
            builder.UseSetting("R2:SecretKey", "test-secret");
            builder.UseSetting("R2:PrivateBucket", "private-test");
            builder.UseSetting("R2:ImageBucket", "");
            builder.UseSetting("R2:PublicMediaDomain", "");
            builder.UseSetting("R2:UseSignedImageUrls", signed.ToString());
            builder.UseSetting("R2:ImageUrlMinutes", minutes.ToString());
        });
        if (valid)
        {
            using var client = factory.CreateClient();
        }
        else
            Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
    }

    private static WebApplicationFactory<Program> CreateFactory(
        bool swagger,
        string? key = null,
        string? value = null
    ) =>
        new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting(
                "ConnectionStrings:Database",
                "Host=localhost;Database=unused_startup_test"
            );
            builder.UseSetting(
                "Jwt:SigningKey",
                "startup-test-only-signing-key-with-at-least-32-bytes"
            );
            builder.UseSetting("Workers:Enabled", "false");
            builder.UseSetting("Delivery:Mode", "Disabled");
            builder.UseSetting("Dojah:Mode", "Disabled");
            builder.UseSetting("Swagger:Enabled", swagger.ToString());
            builder.UseSetting(
                "DataProtection:KeyPath",
                Path.Combine(Path.GetTempPath(), "jajarent-startup-tests", "keys")
            );
            if (key is not null)
                builder.UseSetting(key, value);
        });
}
