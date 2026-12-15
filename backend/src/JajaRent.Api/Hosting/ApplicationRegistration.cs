using JajaRent.Application;
using JajaRent.Infrastructure;

namespace JajaRent.Api.Hosting;

public static class ApplicationRegistration
{
    public static void Configure(this WebApplicationBuilder builder)
    {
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
        builder.Services.AddScoped<BookingService>();
        builder.Services.AddScoped<KycService>();
        builder.Services.AddScoped<AdminService>();
        builder.Services.AddScoped<OutboxBatch>();
    }
}
