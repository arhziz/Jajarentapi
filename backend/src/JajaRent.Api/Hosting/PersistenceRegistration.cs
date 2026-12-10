using JajaRent.Infrastructure;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace JajaRent.Api.Hosting;

public static class PersistenceRegistration
{
    public static void Configure(this WebApplicationBuilder builder)
    {
        var connection = builder.Configuration.GetConnectionString("Database")!;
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
    }
}
