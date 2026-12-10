using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Amazon.Runtime;
using Amazon.S3;
using Asp.Versioning;
using JajaRent.Api.Hosting;
using JajaRent.Application;
using JajaRent.Domain;
using JajaRent.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(
    args.Where(a => a is not ("--migrate" or "--seed" or "--grant-admin")).ToArray()
);
builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();
builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = 1048576);
T Config<T>(string name)
    where T : new() => builder.Configuration.GetSection(name).Get<T>() ?? new();
var jwt = Config<JwtOptions>("Jwt");
var product = Config<ProductOptions>("Product");
var r2 = Config<R2Options>("R2");
var paystack = Config<PaystackOptions>("Paystack");
var dojah = Config<DojahOptions>("Dojah");
var delivery = Config<DeliveryOptions>("Delivery");
var push = Config<PushOptions>("Push");
if (push.Enabled && string.IsNullOrWhiteSpace(push.ProjectId))
    throw new InvalidOperationException(
        "Enabled push delivery requires Push:ProjectId and application default credentials."
    );
builder.Services.AddSingleton(push);
builder.Services.AddSingleton<IPushProvider, FirebasePushProvider>();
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
        throw new InvalidOperationException("Development providers cannot run in production.");
    if (delivery.Mode is not ("Disabled" or "Smtp"))
        throw new InvalidOperationException(
            "Delivery:Mode must be Disabled or Smtp in production."
        );
    if (delivery.Mode == "Smtp" && string.IsNullOrWhiteSpace(delivery.SmtpHost))
        throw new InvalidOperationException("Enabled email delivery requires SMTP configuration.");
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
            || string.IsNullOrWhiteSpace(r2.ImageBucket)
            || r2.ImageBucket == r2.PrivateBucket
            || !Uri.TryCreate(r2.PublicMediaDomain, UriKind.Absolute, out var media)
            || media.Scheme != "https"
        )
    )
        throw new InvalidOperationException(
            "Production requires separate private/public R2 buckets and HTTPS media configuration."
        );
    if (product.KycRequiredRoles.Length > 0 && dojah.Mode != "Dojah")
        throw new InvalidOperationException("Required KYC needs a configured production provider.");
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
var keyPath = builder.Configuration["DataProtection:KeyPath"]
    ?? Path.Combine(builder.Environment.ContentRootPath, ".local", "keys");
builder
    .Services.AddDataProtection()
    .SetApplicationName("JajaRent")
    .PersistKeysToFileSystem(new DirectoryInfo(keyPath));
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseNpgsql(connection, n =>
            n.UseNetTopologySuite()
                .MigrationsHistoryTable("__EFMigrationsHistory", "jajarent")
                .UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery)
        )
        .UseQueryTrackingBehavior(QueryTrackingBehavior.TrackAll)
);
builder
    .Services.AddIdentityCore<AppUser>(o =>
    {
        o.User.RequireUniqueEmail = true;
        o.Password.RequiredLength = 12;
        o.Password.RequireNonAlphanumeric = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddRoles<AppRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();
builder.Services.Configure<DataProtectionTokenProviderOptions>(o =>
    o.TokenLifespan = TimeSpan.FromHours(1)
);
builder.Services.AddScoped<IIdentityService, IdentityService>();
builder.Services.AddScoped<EfStore>();
builder.Services.AddScoped<IStore>(p => p.GetRequiredService<EfStore>());
builder.Services.AddScoped<ISearchIndex>(p => p.GetRequiredService<EfStore>());
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();
builder.Services.AddScoped<ListingService>();
builder.Services.AddScoped<EngagementService>();
builder.Services.AddScoped<MediaService>();
builder.Services.AddScoped<PaymentService>();
builder.Services.AddScoped<KycService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<OutboxBatch>();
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
builder
    .Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.IncludeErrorDetails = false;
        o.MapInboundClaims = false;
        o.TokenValidationParameters = new()
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ClockSkew = TimeSpan.FromSeconds(15),
            RoleClaimType = ClaimTypes.Role,
            NameClaimType = "sub",
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
        };
        o.Events = new JwtBearerEvents
        {
            OnTokenValidated = async ctx =>
            {
                var id = ctx.Principal?.FindFirstValue("sub");
                var user = await ctx
                    .HttpContext.RequestServices.GetRequiredService<UserManager<AppUser>>()
                    .FindByIdAsync(id ?? "");
                if (
                    user == null
                    || user.Suspended
                    || user.SecurityStamp != ctx.Principal?.FindFirstValue("stamp")
                )
                    ctx.Fail("Account or session is no longer valid.");
            },
        };
    });
builder.Services.AddAuthorization(o =>
{
    o.AddPolicy("Advertiser", p => p.RequireRole(Roles.Advertisers));
});
builder
    .Services.AddControllers(o => o.ModelBinderProviders.Insert(0, new EnumBindingProvider()))
    .AddJsonOptions(o =>
        o.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false)
        )
    );
builder
    .Services.AddApiVersioning(o =>
    {
        o.DefaultApiVersion = new ApiVersion(1, 0);
        o.ReportApiVersions = true;
        o.ApiVersionReader = new UrlSegmentApiVersionReader();
    })
    .AddMvc()
    .AddApiExplorer(o =>
    {
        o.GroupNameFormat = "'v'V";
        o.SubstituteApiVersionInUrl = true;
    });
builder.Services.AddProblemDetails(o =>
    o.CustomizeProblemDetails = c =>
        c.ProblemDetails.Extensions["traceId"] = c.HttpContext.TraceIdentifier
);
builder.Services.AddExceptionHandler<Errors>();
var origins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>() ?? [];
if (origins.Any(o => o == "*" || !Uri.TryCreate(o, UriKind.Absolute, out _)))
    throw new InvalidOperationException("CORS requires explicit valid origins.");
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders =
        Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedFor
        | Microsoft.AspNetCore.HttpOverrides.ForwardedHeaders.XForwardedProto;
    o.ForwardLimit = 1;
    foreach (
        var address in builder.Configuration.GetSection("ReverseProxy:KnownProxies").Get<string[]>()
            ?? []
    )
        o.KnownProxies.Add(System.Net.IPAddress.Parse(address));
});
builder.Services.AddCors(o =>
    o.AddDefaultPolicy(p => p.WithOrigins(origins).AllowAnyHeader().AllowAnyMethod())
);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = 429;
    string Key(HttpContext c) =>
        c.User.FindFirstValue("sub") ?? c.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c =>
        RateLimitPartition.GetFixedWindowLimiter(Key(c), _ =>
            new()
            {
                PermitLimit = 300,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }
        )
    );
    o.AddPolicy("auth", c =>
        RateLimitPartition.GetFixedWindowLimiter(Key(c), _ =>
            new()
            {
                PermitLimit = builder.Configuration.GetValue("RateLimits:AuthPerMinute", 15),
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }
        )
    );
    o.AddPolicy("contact", c =>
        RateLimitPartition.GetFixedWindowLimiter(Key(c), _ =>
            new()
            {
                PermitLimit = 20,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }
        )
    );
    o.OnRejected = async (ctx, ct) =>
    {
        ctx.HttpContext.Response.StatusCode = 429;
        await ctx
            .HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>()
            .WriteAsync(
                new()
                {
                    HttpContext = ctx.HttpContext,
                    ProblemDetails = new()
                    {
                        Status = 429,
                        Title = "Too many requests. Try again later.",
                    },
                }
            );
    };
});
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(o =>
{
    o.SwaggerDoc(
        "v1",
        new()
        {
            Title = "JajaRent API",
            Version = "v1",
            Description =
                "Shared website and mobile backend. PATCH property/profile requests supply the complete editable representation. Errors use ProblemDetails.",
        }
    );
    o.AddSecurityDefinition(
        "Bearer",
        new()
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
        }
    );
    o.OperationFilter<SwaggerSecurity>();
    o.CustomSchemaIds(t => t.FullName?.Replace('+', '.'));
});
builder.Services.AddHealthChecks().AddCheck<DatabaseHealth>("database", tags: ["ready"]);
var app = builder.Build();
if (args.Contains("--migrate") || args.Contains("--seed") || args.Contains("--grant-admin"))
{
    using var scope = app.Services.CreateScope();
    var services = scope.ServiceProvider;
    if (args.Contains("--migrate"))
        await services.GetRequiredService<AppDbContext>().Database.MigrateAsync();
    if (args.Contains("--seed"))
        await Seed.Run(services);
    if (args.Contains("--grant-admin"))
    {
        var email = Environment.GetEnvironmentVariable("JAJARENT_ADMIN_EMAIL")
            ?? throw new InvalidOperationException("JAJARENT_ADMIN_EMAIL is required.");
        var users = services.GetRequiredService<UserManager<AppUser>>();
        var account = await users.FindByEmailAsync(email)
            ?? throw new InvalidOperationException("Register and verify the admin account first.");
        if (!account.EmailConfirmed)
            throw new InvalidOperationException("Admin email must be verified.");
        var result = await users.AddToRoleAsync(account, Roles.Admin);
        if (!result.Succeeded)
            throw new InvalidOperationException("Admin grant failed.");
        var db = services.GetRequiredService<AppDbContext>();
        db.Add(
            new AdminAuditLog
            {
                ActorId = account.Id,
                TargetId = account.Id,
                Action = "user.admin_bootstrap",
                Reason = "Operator command",
            }
        );
        await db.SaveChangesAsync();
    }
    return;
}
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();
app.Use(
    async (context, next) =>
    {
        context.Response.Headers["X-Content-Type-Options"] = "nosniff";
        context.Response.Headers["X-Frame-Options"] = "DENY";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
        context.Response.Headers["X-Correlation-ID"] = context.TraceIdentifier;
        context.Response.Headers.CacheControl = "no-store";
        await next();
    }
);
if (!app.Environment.IsDevelopment() && !app.Environment.IsEnvironment("Testing"))
    app.UseHsts();
app.UseCors();
app.UseAuthentication();
app.UseRateLimiter();
app.UseAuthorization();
if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/swagger/v1/swagger.json", "JajaRent v1"));
}
app.MapControllers();
app.MapHealthChecks("/health/live", new() { Predicate = _ => false });
app.MapHealthChecks("/health/ready", new() { Predicate = r => r.Tags.Contains("ready") });
app.Run();

public partial class Program;

public sealed class DatabaseHealth(AppDbContext db) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken ct = default
    )
    {
        try
        {
            return
                await db.Database.CanConnectAsync(ct)
                && !(await db.Database.GetPendingMigrationsAsync(ct)).Any()
                ? HealthCheckResult.Healthy()
                : HealthCheckResult.Unhealthy("Database unavailable or migrations pending.");
        }
        catch
        {
            return HealthCheckResult.Unhealthy("Database unavailable.");
        }
    }
}
