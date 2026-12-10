using JajaRent.Domain;
using JajaRent.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace JajaRent.Api.Hosting;

public static class MaintenanceCommands
{
    public static async Task<bool> ExecuteAsync(WebApplication app, string[] args)
    {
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
                    ?? throw new InvalidOperationException(
                        "Register and verify the admin account first."
                    );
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
            return true;
        }
        return false;
    }
}
