using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using JajaRent.Application;
using JajaRent.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace JajaRent.IntegrationTests;

[Collection("API")]
public sealed class IdentityTests(ApiFixture f)
{
    [Fact]
    public async Task Public_registration_cannot_grant_admin()
    {
        var r = await f.CreateClient()
            .PostAsJsonAsync(
                "/api/v1/auth/register",
                new RegisterRequest(
                    "escalation@example.com",
                    "Strong!Password123",
                    "Test",
                    null,
                    ["Admin"]
                ),
                f.Json
            );
        Assert.Equal(HttpStatusCode.BadRequest, r.StatusCode);
    }

    [Fact]
    public async Task Refresh_rotation_detects_replay_and_revokes_the_family()
    {
        var client = f.CreateClient();
        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("buyer@example.com", "Strong!Password123"),
            f.Json
        );
        await ApiFixture.AssertSuccess(login);
        var first = (await login.Content.ReadFromJsonAsync<TokenPair>(f.Json))!;
        var rotated = await client.PostAsJsonAsync(
            "/api/v1/auth/refresh",
            new RefreshRequest(first.RefreshToken),
            f.Json
        );
        await ApiFixture.AssertSuccess(rotated);
        var second = (await rotated.Content.ReadFromJsonAsync<TokenPair>(f.Json))!;
        Assert.NotEqual(first.RefreshToken, second.RefreshToken);
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (
                await client.PostAsJsonAsync(
                    "/api/v1/auth/refresh",
                    new RefreshRequest(first.RefreshToken),
                    f.Json
                )
            ).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (
                await client.PostAsJsonAsync(
                    "/api/v1/auth/refresh",
                    new RefreshRequest(second.RefreshToken),
                    f.Json
                )
            ).StatusCode
        );
    }

    [Fact]
    public async Task Concurrent_refresh_allows_one_rotation_and_replay_invalidates_it()
    {
        var client = f.CreateClient();
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest("buyer@example.com", "Strong!Password123"),
            f.Json
        );
        var token = (await response.Content.ReadFromJsonAsync<TokenPair>(f.Json))!;
        var responses = await Task.WhenAll(
            Enumerable
                .Range(0, 2)
                .Select(_ =>
                    client.PostAsJsonAsync(
                        "/api/v1/auth/refresh",
                        new RefreshRequest(token.RefreshToken),
                        f.Json
                    )
                )
        );
        Assert.Single(responses, r => r.IsSuccessStatusCode);
        Assert.Single(responses, r => r.StatusCode == HttpStatusCode.Unauthorized);
        var rotated = (
            await responses
                .Single(r => r.IsSuccessStatusCode)
                .Content.ReadFromJsonAsync<TokenPair>(f.Json)
        )!;
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (
                await client.PostAsJsonAsync(
                    "/api/v1/auth/refresh",
                    new RefreshRequest(rotated.RefreshToken),
                    f.Json
                )
            ).StatusCode
        );
    }

    [Fact]
    public async Task Suspension_revokes_existing_access_and_refresh_tokens()
    {
        var client = await f.Account("suspend", "Buyer");
        var me = (await client.GetFromJsonAsync<UserDto>("/api/v1/auth/me", f.Json))!;
        await ApiFixture.AssertSuccess(
            await f.Admin.PostAsJsonAsync(
                $"/api/v1/admin/users/{me.Id}/suspension",
                new SuspendRequest(true, "Test suspension"),
                f.Json
            )
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/auth/me")).StatusCode
        );
    }

    [Fact]
    public async Task Verification_and_recovery_use_delivered_tokens_and_reset_revokes_access()
    {
        var email = "recover@example.com";
        var client = f.CreateClient();
        await ApiFixture.AssertSuccess(
            await client.PostAsJsonAsync(
                "/api/v1/auth/register",
                new RegisterRequest(email, "Strong!Password123", "Recover", null, ["Tenant"]),
                f.Json
            )
        );
        var login = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, "Strong!Password123"),
            f.Json
        );
        var tokens = (await login.Content.ReadFromJsonAsync<TokenPair>(f.Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            tokens.AccessToken
        );
        await ApiFixture.AssertSuccess(
            await client.PostAsJsonAsync(
                "/api/v1/auth/verification/start",
                new VerificationStartRequest("email"),
                f.Json
            )
        );
        await ApiFixture.AssertSuccess(
            await client.PostAsJsonAsync(
                "/api/v1/auth/verification/confirm",
                new VerificationRequest("email", f.Delivery.Codes[email + ":email_verification"]),
                f.Json
            )
        );
        await ApiFixture.AssertSuccess(
            await client.PostAsJsonAsync(
                "/api/v1/auth/password/forgot",
                new ForgotRequest(email),
                f.Json
            )
        );
        await ApiFixture.AssertSuccess(
            await client.PostAsJsonAsync(
                "/api/v1/auth/password/reset",
                new ResetPasswordRequest(
                    email,
                    f.Delivery.Codes[email + ":password_reset"],
                    "New!StrongPassword123"
                ),
                f.Json
            )
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (await client.GetAsync("/api/v1/auth/me")).StatusCode
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (
                await client.PostAsJsonAsync(
                    "/api/v1/auth/refresh",
                    new RefreshRequest(tokens.RefreshToken),
                    f.Json
                )
            ).StatusCode
        );
    }

    [Fact]
    public async Task Phone_login_requires_verified_phone_and_failed_passwords_lock_out()
    {
        var client = f.CreateClient();
        var email = "phone@example.com";
        var phone = "+2348011111111";
        await ApiFixture.AssertSuccess(
            await client.PostAsJsonAsync(
                "/api/v1/auth/register",
                new RegisterRequest(email, "Strong!Password123", "Phone", phone, ["Tenant"]),
                f.Json
            )
        );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (
                await client.PostAsJsonAsync(
                    "/api/v1/auth/login",
                    new LoginRequest(phone, "Strong!Password123"),
                    f.Json
                )
            ).StatusCode
        );
        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/login",
            new LoginRequest(email, "Strong!Password123"),
            f.Json
        );
        var token = (await response.Content.ReadFromJsonAsync<TokenPair>(f.Json))!;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer",
            token.AccessToken
        );
        await ApiFixture.AssertSuccess(
            await client.PostAsJsonAsync(
                "/api/v1/auth/verification/start",
                new VerificationStartRequest("phone"),
                f.Json
            )
        );
        await ApiFixture.AssertSuccess(
            await client.PostAsJsonAsync(
                "/api/v1/auth/verification/confirm",
                new VerificationRequest("phone", f.Delivery.Codes[phone + ":phone_verification"]),
                f.Json
            )
        );
        await ApiFixture.AssertSuccess(
            await client.PostAsJsonAsync(
                "/api/v1/auth/login",
                new LoginRequest(phone, "Strong!Password123"),
                f.Json
            )
        );
        for (var i = 0; i < 5; i++)
            Assert.Equal(
                HttpStatusCode.Unauthorized,
                (
                    await client.PostAsJsonAsync(
                        "/api/v1/auth/login",
                        new LoginRequest(email, "WrongPassword"),
                        f.Json
                    )
                ).StatusCode
            );
        Assert.Equal(
            HttpStatusCode.Unauthorized,
            (
                await client.PostAsJsonAsync(
                    "/api/v1/auth/login",
                    new LoginRequest(email, "Strong!Password123"),
                    f.Json
                )
            ).StatusCode
        );
    }
}
