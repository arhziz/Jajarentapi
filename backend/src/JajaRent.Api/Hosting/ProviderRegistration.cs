using Amazon.Runtime;
using Amazon.S3;
using JajaRent.Application;
using JajaRent.Infrastructure;

namespace JajaRent.Api.Hosting;

public static class ProviderRegistration
{
    public static void Configure(this WebApplicationBuilder builder)
    {
        var dojah = builder.Configuration.GetSection("Dojah").Get<DojahOptions>() ?? new();
        var r2 = builder.Configuration.GetSection("R2").Get<R2Options>() ?? new();
        builder.Services.AddSingleton<IPushProvider, FirebasePushProvider>();
        builder.Services.AddHttpClient<IPaymentGateway, PaystackGateway>(c =>
            c.Timeout = TimeSpan.FromSeconds(15)
        );
        builder.Services.AddHttpClient<IAccountDelivery, AccountDelivery>(c =>
            c.Timeout = TimeSpan.FromSeconds(15)
        );
        builder.Services.AddSingleton<IKycProvider>(_ =>
            dojah.Mode == "Mock" ? new DevelopmentKycProvider() : new DojahKycProvider(dojah)
        );
        builder.Services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client(
            string.IsNullOrWhiteSpace(r2.AccessKey)
                ? new AnonymousAWSCredentials()
                : new BasicAWSCredentials(r2.AccessKey, r2.SecretKey),
            new AmazonS3Config
            {
                ServiceURL = string.IsNullOrWhiteSpace(r2.Endpoint)
                    ? "https://unconfigured.invalid"
                    : r2.Endpoint,
                AuthenticationRegion = "auto",
                ForcePathStyle = true,
            }
        ));
        builder.Services.AddScoped<IImageStorageService, CloudflareR2ImageStorageService>();
        if (builder.Configuration.GetValue("Workers:Enabled", true))
            builder.Services.AddHostedService<OutboxProcessor>();
    }
}
