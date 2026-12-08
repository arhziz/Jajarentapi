using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using JajaRent.Application;
using JajaRent.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace JajaRent.Infrastructure;

public sealed class JwtOptions
{
    public string Issuer { get; set; } = "JajaRent";
    public string Audience { get; set; } = "JajaRent.Clients";
    public string SigningKey { get; set; } = "";
    public int AccessMinutes { get; set; } = 10;
    public int RefreshDays { get; set; } = 30;
}

public sealed class IdentityService(
    UserManager<AppUser> users,
    AppDbContext db,
    IStore store,
    JwtOptions jwt,
    IAccountDelivery delivery
) : IIdentityService
{
    private static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    private static void Check(IdentityResult r)
    {
        if (!r.Succeeded)
            throw new ApiException(400, string.Join(" ", r.Errors.Select(e => e.Description)));
    }

    public async Task<UserDto> Register(RegisterRequest r, CancellationToken ct)
    {
        if (r.Roles.Any(role => !Roles.Public.Contains(role)) || r.Roles.Length == 0)
            throw new ApiException(400, "Invalid public account role.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var u = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = r.Email.Trim(),
            Email = r.Email.Trim(),
            PhoneNumber = r.Phone,
            LockoutEnabled = true,
        };
        var result = await users.CreateAsync(u, r.Password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code.StartsWith("Duplicate")))
                throw new ApiException(400, "Registration could not be completed.");
            Check(result);
        }
        Check(await users.AddToRolesAsync(u, r.Roles.Distinct()));
        db.Add(
            new UserProfile
            {
                UserId = u.Id,
                DisplayName = r.DisplayName,
                ContactEmail = u.Email,
                ContactPhone = u.PhoneNumber,
            }
        );
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await Dto(u);
    }

    private async Task<AppUser?> Find(string identifier, CancellationToken ct) =>
        identifier.StartsWith('+')
            ? await users.Users.SingleOrDefaultAsync(u => u.PhoneNumber == identifier, ct)
            : await users.FindByEmailAsync(identifier.Trim());

    public async Task<TokenPair> Login(LoginRequest r, CancellationToken ct)
    {
        var u = await Find(r.Identifier, ct);
        if (u == null)
        {
            _ = new PasswordHasher<AppUser>().HashPassword(new AppUser(), r.Password);
            throw new ApiException(401, "Invalid credentials.");
        }
        if (u.Suspended || await users.IsLockedOutAsync(u))
            throw new ApiException(401, "Invalid credentials.");
        if (!await users.CheckPasswordAsync(u, r.Password))
        {
            await users.AccessFailedAsync(u);
            throw new ApiException(401, "Invalid credentials.");
        }
        if (r.Identifier.StartsWith('+') && !u.PhoneNumberConfirmed)
            throw new ApiException(
                401,
                "Verify your phone using an email login before signing in with it."
            );
        await users.ResetAccessFailedCountAsync(u);
        return await Issue(u, Guid.NewGuid(), ct);
    }

    private async Task<TokenPair> Issue(AppUser u, Guid family, CancellationToken ct)
    {
        var expiry = DateTimeOffset.UtcNow.AddMinutes(jwt.AccessMinutes);
        var roles = await users.GetRolesAsync(u);
        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, u.Id.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new("stamp", u.SecurityStamp ?? ""),
        ];
        claims.AddRange(roles.Select(r => new Claim(ClaimTypes.Role, r)));
        var token = new JwtSecurityToken(
            jwt.Issuer,
            jwt.Audience,
            claims,
            expires: expiry.UtcDateTime,
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
                SecurityAlgorithms.HmacSha256
            )
        );
        var refresh = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
        db.Add(
            new RefreshSession
            {
                UserId = u.Id,
                FamilyId = family,
                TokenHash = Hash(refresh),
                ExpiresAt = DateTimeOffset.UtcNow.AddDays(jwt.RefreshDays),
            }
        );
        await db.SaveChangesAsync(ct);
        return new(new JwtSecurityTokenHandler().WriteToken(token), refresh, expiry);
    }

    public async Task<TokenPair> Refresh(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var initial = await db.Set<RefreshSession>()
            .AsNoTracking()
            .SingleOrDefaultAsync(s => s.TokenHash == hash, ct)
            ?? throw new ApiException(401, "Invalid session.");
        await using var tx = await store.Begin("refresh:" + initial.FamilyId, ct);
        var s = await db.Set<RefreshSession>().SingleAsync(s => s.Id == initial.Id, ct);
        if (s.RevokedAt != null)
        {
            await db.Set<RefreshSession>()
                .Where(x => x.FamilyId == s.FamilyId && x.RevokedAt == null)
                .ExecuteUpdateAsync(
                    x => x.SetProperty(p => p.RevokedAt, DateTimeOffset.UtcNow),
                    ct
                );
            await tx.Commit(ct);
            throw new ApiException(401, "Refresh token reuse detected. Sign in again.");
        }
        var u = await users.FindByIdAsync(s.UserId.ToString());
        if (
            u == null
            || u.Suspended
            || s.ExpiresAt <= DateTimeOffset.UtcNow
            || await users.IsLockedOutAsync(u)
        )
            throw new ApiException(401, "Invalid session.");
        s.RevokedAt = DateTimeOffset.UtcNow;
        var pair = await Issue(u, s.FamilyId, ct);
        await tx.Commit(ct);
        return pair;
    }

    public async Task Logout(string token, CancellationToken ct)
    {
        var hash = Hash(token);
        var s = await db.Set<RefreshSession>()
            .AsNoTracking()
            .SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
        if (s == null)
            return;
        await using var tx = await store.Begin("refresh:" + s.FamilyId, ct);
        await db.Set<RefreshSession>()
            .Where(x => x.FamilyId == s.FamilyId && x.RevokedAt == null)
            .ExecuteUpdateAsync(x => x.SetProperty(p => p.RevokedAt, DateTimeOffset.UtcNow), ct);
        await tx.Commit(ct);
    }

    private async Task<UserDto> Dto(AppUser u) =>
        new(
            u.Id,
            u.Email!,
            u.PhoneNumber,
            u.EmailConfirmed,
            u.PhoneNumberConfirmed,
            u.Suspended,
            (await users.GetRolesAsync(u)).ToList()
        );

    public async Task<UserDto> Get(Guid id, CancellationToken ct) =>
        await Dto(
            await users.FindByIdAsync(id.ToString())
                ?? throw new ApiException(404, "User not found.")
        );

    public async Task Forgot(string identifier, CancellationToken ct)
    {
        var u = await Find(identifier, ct);
        if (u == null || u.Suspended || !u.EmailConfirmed)
            return;
        await delivery.Send(
            "email",
            u.Email!,
            "password_reset",
            await users.GeneratePasswordResetTokenAsync(u),
            ct
        );
    }

    public async Task Reset(ResetPasswordRequest r, CancellationToken ct)
    {
        var u = await Find(r.Identifier, ct);
        if (u == null || !u.EmailConfirmed)
            throw new ApiException(400, "Invalid recovery request.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        Check(await users.ResetPasswordAsync(u, r.Token, r.Password));
        await db.Set<RefreshSession>()
            .Where(s => s.UserId == u.Id && s.RevokedAt == null)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.RevokedAt, DateTimeOffset.UtcNow), ct);
        await tx.CommitAsync(ct);
    }

    public async Task StartVerification(Guid id, string channel, CancellationToken ct)
    {
        var u = await users.FindByIdAsync(id.ToString())
            ?? throw new ApiException(404, "User not found.");
        if (channel == "email")
            await delivery.Send(
                channel,
                u.Email!,
                "email_verification",
                await users.GenerateEmailConfirmationTokenAsync(u),
                ct
            );
        else
        {
            if (u.PhoneNumber == null)
                throw new ApiException(400, "No phone is registered.");
            await delivery.Send(
                channel,
                u.PhoneNumber,
                "phone_verification",
                await users.GenerateChangePhoneNumberTokenAsync(u, u.PhoneNumber),
                ct
            );
        }
    }

    public async Task ConfirmVerification(Guid id, VerificationRequest r, CancellationToken ct)
    {
        var u = await users.FindByIdAsync(id.ToString())
            ?? throw new ApiException(404, "User not found.");
        Check(
            r.Channel == "email"
                ? await users.ConfirmEmailAsync(u, r.Token)
                : await users.ChangePhoneNumberAsync(u, u.PhoneNumber!, r.Token)
        );
    }

    public async Task<Page<UserDto>> Users(string? search, PageRequest p, CancellationToken ct)
    {
        var q = users.Users;
        if (!string.IsNullOrWhiteSpace(search))
        {
            var norm = search.ToUpperInvariant();
            q = q.Where(u => u.NormalizedEmail != null && u.NormalizedEmail.StartsWith(norm));
        }
        var total = await q.CountAsync(ct);
        var rows = await q.OrderBy(u => u.Id).Skip(p.Skip).Take(p.PageSize).ToListAsync(ct);
        var list = new List<UserDto>();
        foreach (var u in rows)
            list.Add(await Dto(u));
        return new(list, total, p.PageNumber, p.PageSize);
    }

    public async Task Suspend(
        Guid actor,
        Guid id,
        bool suspended,
        string reason,
        CancellationToken ct
    )
    {
        if (actor == id)
            throw new ApiException(400, "You cannot suspend your own admin account.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var u = await users.FindByIdAsync(id.ToString())
            ?? throw new ApiException(404, "User not found.");
        u.Suspended = suspended;
        Check(await users.UpdateSecurityStampAsync(u));
        Check(await users.UpdateAsync(u));
        await db.Set<RefreshSession>()
            .Where(s => s.UserId == id && s.RevokedAt == null)
            .ExecuteUpdateAsync(x => x.SetProperty(s => s.RevokedAt, DateTimeOffset.UtcNow), ct);
        store.Audit(actor, suspended ? "user.suspended" : "user.restored", id, reason);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
}
