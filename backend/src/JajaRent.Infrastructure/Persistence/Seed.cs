using JajaRent.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace JajaRent.Infrastructure;

public static class Seed
{
    public static async Task Run(IServiceProvider services, CancellationToken ct = default)
    {
        var roles = services.GetRequiredService<RoleManager<AppRole>>();
        foreach (var name in Roles.Public.Append(Roles.Admin))
            if (!await roles.RoleExistsAsync(name))
            {
                var result = await roles.CreateAsync(
                    new AppRole { Id = Guid.NewGuid(), Name = name }
                );
                if (!result.Succeeded)
                    throw new InvalidOperationException("Role seeding failed.");
            }
        var db = services.GetRequiredService<AppDbContext>();
        string[] names = ["Parking", "Water supply", "Security", "Balcony", "Power backup"];
        foreach (var name in names)
            if (!await db.Set<Amenity>().AnyAsync(a => a.Name == name, ct))
                db.Add(new Amenity { Name = name });
        await db.SaveChangesAsync(ct);
    }
}
