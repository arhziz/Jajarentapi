using System.Security.Claims;
using System.Threading.RateLimiting;

namespace JajaRent.Api.Hosting;

public static class HttpSecurityRegistration
{
    public static void Configure(this WebApplicationBuilder builder)
    {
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
                var address in builder
                    .Configuration.GetSection("ReverseProxy:KnownProxies")
                    .Get<string[]>()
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
                c.User.FindFirstValue("sub")
                ?? c.Connection.RemoteIpAddress?.ToString()
                ?? "unknown";
            o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(c =>
                RateLimitPartition.GetFixedWindowLimiter(Key(c), _ =>
                    new()
                    {
                        PermitLimit = builder.Configuration.GetValue(
                            "RateLimits:GlobalPerMinute",
                            300
                        ),
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }
                )
            );
            o.AddPolicy("auth", c =>
                RateLimitPartition.GetFixedWindowLimiter(Key(c), _ =>
                    new()
                    {
                        PermitLimit = builder.Configuration.GetValue(
                            "RateLimits:AuthPerMinute",
                            15
                        ),
                        Window = TimeSpan.FromMinutes(1),
                        QueueLimit = 0,
                    }
                )
            );
            o.AddPolicy("contact", c =>
                RateLimitPartition.GetFixedWindowLimiter(Key(c), _ =>
                    new()
                    {
                        PermitLimit = builder.Configuration.GetValue(
                            "RateLimits:ContactPerMinute",
                            20
                        ),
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
    }
}
