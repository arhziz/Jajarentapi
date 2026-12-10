using System.Security.Claims;
using System.Text;
using JajaRent.Application;
using JajaRent.Domain;
using JajaRent.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;

namespace JajaRent.Api.Hosting;

public static class IdentityRegistration
{
    public static void Configure(this WebApplicationBuilder builder)
    {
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
        var jwt = builder.Configuration.GetSection("Jwt").Get<JwtOptions>()!;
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
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwt.SigningKey)
                    ),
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
    }
}
