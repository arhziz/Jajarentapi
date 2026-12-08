using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace JajaRent.Infrastructure;

public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connection = Environment.GetEnvironmentVariable("ConnectionStrings__Database")
            ?? "Host=localhost;Database=jajarent;Username=jajarent";
        return new(
            new DbContextOptionsBuilder<AppDbContext>()
                .UseNpgsql(connection, o =>
                    o.UseNetTopologySuite()
                        .MigrationsHistoryTable("__EFMigrationsHistory", "jajarent")
                )
                .Options,
            new EphemeralDataProtectionProvider()
        );
    }
}
