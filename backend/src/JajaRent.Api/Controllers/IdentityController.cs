using JajaRent.Application;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace JajaRent.Api.Controllers;

[EnableRateLimiting("auth")]
public sealed class IdentityController(
    IIdentityService identity,
    ICurrentUser user,
    EngagementService engagement
) : ApiControllerBase
{
    [HttpPost("auth/register"), AllowAnonymous]
    public Task<UserDto> Register(RegisterRequest r, CancellationToken ct) =>
        identity.Register(r, ct);

    [HttpPost("auth/login"), AllowAnonymous]
    public Task<TokenPair> Login(LoginRequest r, CancellationToken ct) => identity.Login(r, ct);

    [HttpPost("auth/refresh"), AllowAnonymous]
    public Task<TokenPair> Refresh(RefreshRequest r, CancellationToken ct) =>
        identity.Refresh(r.RefreshToken, ct);

    [HttpPost("auth/logout"), AllowAnonymous]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Logout(RefreshRequest r, CancellationToken ct)
    {
        await identity.Logout(r.RefreshToken, ct);
        return NoContent();
    }

    [HttpPost("auth/password/forgot"), AllowAnonymous]
    [ProducesResponseType(typeof(RecoveryAcceptedDto), 202)]
    public async Task<IActionResult> Forgot(ForgotRequest r, CancellationToken ct)
    {
        await identity.Forgot(r.Identifier, ct);
        return Accepted(
            new RecoveryAcceptedDto(
                "If this account is eligible, recovery instructions will be sent."
            )
        );
    }

    [HttpPost("auth/password/reset"), AllowAnonymous]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Reset(ResetPasswordRequest r, CancellationToken ct)
    {
        await identity.Reset(r, ct);
        return NoContent();
    }

    [HttpPost("auth/verification/start")]
    [ProducesResponseType(202)]
    public async Task<IActionResult> Start(VerificationStartRequest r, CancellationToken ct)
    {
        await identity.StartVerification(user.Id, r.Channel, ct);
        return Accepted();
    }

    [HttpPost("auth/verification/confirm")]
    [ProducesResponseType(204)]
    public async Task<IActionResult> Confirm(VerificationRequest r, CancellationToken ct)
    {
        await identity.ConfirmVerification(user.Id, r, ct);
        return NoContent();
    }

    [HttpGet("auth/me")]
    public Task<UserDto> Me(CancellationToken ct) => identity.Get(user.Id, ct);

    [HttpGet("me")]
    public Task<ProfileDto> Profile(CancellationToken ct) => engagement.Profile(ct);

    [HttpPatch("me")]
    public Task<ProfileDto> Profile(ProfileRequest r, CancellationToken ct) =>
        engagement.UpdateProfile(r, ct);
}

public record RecoveryAcceptedDto(string Message);
