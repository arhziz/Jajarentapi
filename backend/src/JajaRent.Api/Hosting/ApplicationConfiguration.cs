using System.Text;
using JajaRent.Application;
using JajaRent.Domain;
using JajaRent.Infrastructure;

namespace JajaRent.Api.Hosting;

public static class ApplicationConfiguration
{
    public static void Configure(this WebApplicationBuilder builder)
    {
        T Config<T>(string name)
            where T : new() => builder.Configuration.GetSection(name).Get<T>() ?? new();
        var jwt = Config<JwtOptions>("Jwt");
        var product = Config<ProductOptions>("Product");
        var r2 = Config<R2Options>("R2");
        if (r2.ImageUrlMinutes is < 1 or > 60)
            throw new InvalidOperationException("R2:ImageUrlMinutes must be between 1 and 60.");
        var paystack = Config<PaystackOptions>("Paystack");
        var dojah = Config<DojahOptions>("Dojah");
        var delivery = Config<DeliveryOptions>("Delivery");
        var push = Config<PushOptions>("Push");
        if (push.Enabled && string.IsNullOrWhiteSpace(push.ProjectId))
            throw new InvalidOperationException(
                "Enabled push delivery requires Push:ProjectId and application default credentials."
            );
        builder.Services.AddSingleton(push);
        var connection = builder.Configuration.GetConnectionString("Database");
        if (string.IsNullOrWhiteSpace(connection))
            throw new InvalidOperationException("ConnectionStrings:Database is required.");
        if (
            Encoding.UTF8.GetByteCount(jwt.SigningKey) < 32
            || jwt.SigningKey.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase)
        )
            throw new InvalidOperationException(
                "Jwt:SigningKey must be a random secret of at least 32 bytes."
            );
        if (jwt.AccessMinutes is < 1 or > 30 || jwt.RefreshDays is < 1 or > 90)
            throw new InvalidOperationException("Invalid JWT lifetime configuration.");
        if (!builder.Environment.IsDevelopment() && !builder.Environment.IsEnvironment("Testing"))
        {
            if (dojah.Mode == "Mock" || delivery.Mode == "Pickup")
                throw new InvalidOperationException(
                    "Development providers cannot run in production."
                );
            if (delivery.Mode is not ("Disabled" or "Smtp"))
                throw new InvalidOperationException(
                    "Delivery:Mode must be Disabled or Smtp in production."
                );
            if (delivery.Mode == "Smtp" && string.IsNullOrWhiteSpace(delivery.SmtpHost))
                throw new InvalidOperationException(
                    "Enabled email delivery requires SMTP configuration."
                );
            var storageConfigured = new[]
            {
                r2.Endpoint,
                r2.AccessKey,
                r2.SecretKey,
                r2.PrivateBucket,
                r2.ImageBucket,
                r2.PublicMediaDomain,
            }.Any(value => !string.IsNullOrWhiteSpace(value));
            if (
                storageConfigured
                && (
                    !Uri.TryCreate(r2.Endpoint, UriKind.Absolute, out var endpoint)
                    || endpoint.Scheme != "https"
                    || string.IsNullOrWhiteSpace(r2.AccessKey)
                    || string.IsNullOrWhiteSpace(r2.SecretKey)
                    || string.IsNullOrWhiteSpace(r2.PrivateBucket)
                    || (!r2.UseSignedImageUrls && (
                        string.IsNullOrWhiteSpace(r2.ImageBucket)
                        || r2.ImageBucket == r2.PrivateBucket
                        || !Uri.TryCreate(r2.PublicMediaDomain, UriKind.Absolute, out var media)
                        || media.Scheme != "https"))
                )
            )
                throw new InvalidOperationException(
                    "Production requires R2 credentials, an HTTPS endpoint and a private bucket. Public image mode also requires a separate image bucket and HTTPS media domain."
                );
            if (product.KycRequiredRoles.Length > 0 && dojah.Mode != "Dojah")
                throw new InvalidOperationException(
                    "Required KYC needs a configured production provider."
                );
        }
        if (
            product.PaymentsEnabled
            && (
                string.IsNullOrWhiteSpace(paystack.SecretKey)
                || string.IsNullOrWhiteSpace(paystack.WebhookSecret)
                || !Uri.TryCreate(paystack.CallbackUrl, UriKind.Absolute, out var callback)
                || callback.Scheme != "https"
            )
        )
            throw new InvalidOperationException(
                "Enabled payments require Paystack API/webhook secrets and an HTTPS callback URL."
            );
        if (product.KycRequiredRoles.Any(r => !Roles.Advertisers.Contains(r)))
            throw new InvalidOperationException("KYC roles must be advertiser roles.");
        builder.Services.AddSingleton(jwt);
        builder.Services.AddSingleton(product);
        builder.Services.AddSingleton(r2);
        builder.Services.AddSingleton(paystack);
        builder.Services.AddSingleton(dojah);
        builder.Services.AddSingleton(delivery);
    }
}
