using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FamilyNest.Application.Auth;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace FamilyNest.Tests.Api;

public sealed class AuthEndpointsTests
{
    private const string SigningKey = "test-signing-key-with-at-least-32-bytes";

    private static readonly AuthSession Session = new("access", "refresh",
        DateTimeOffset.UtcNow.AddMinutes(15), DateTimeOffset.UtcNow.AddDays(365), false);

    [Fact]
    public async Task SignedInRoutes_RequireAuthentication()
    {
        var auth = new RecordingAuthService();
        using var factory = new AuthApiFactory(auth);
        using var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
            "/api/v1/auth/password-reset-codes", new { userId = Guid.NewGuid() })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync(
            "/api/v1/auth/change-password", new { currentPassword = "a", newPassword = "b" })).StatusCode);
        Assert.Equal(0, auth.Calls);
    }

    [Fact]
    public async Task PasswordResetCode_IsCreatedForTheRequestedMember()
    {
        var requester = Guid.NewGuid();
        var member = Guid.NewGuid();
        var expiresAt = DateTimeOffset.UtcNow.AddHours(1);
        var auth = new RecordingAuthService
        {
            CodeResult = new PasswordResetCodeResult(PasswordResetCodeStatus.Created, "123456", expiresAt)
        };
        using var factory = new AuthApiFactory(auth);
        using var client = CreateAuthenticatedClient(factory, requester);

        var response = await client.PostAsJsonAsync("/api/v1/auth/password-reset-codes", new { userId = member });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((requester, member), auth.CodeRequest);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("123456", body.RootElement.GetProperty("code").GetString());
        Assert.Equal(expiresAt, body.RootElement.GetProperty("expiresAt").GetDateTimeOffset());
    }

    [Theory]
    [InlineData(PasswordResetCodeStatus.NotFamilyMember, HttpStatusCode.NotFound)]
    [InlineData(PasswordResetCodeStatus.TooManyCodes, HttpStatusCode.TooManyRequests)]
    public async Task PasswordResetCode_ReportsRefusals(PasswordResetCodeStatus status, HttpStatusCode expected)
    {
        var auth = new RecordingAuthService { CodeResult = new PasswordResetCodeResult(status) };
        using var factory = new AuthApiFactory(auth);
        using var client = CreateAuthenticatedClient(factory, Guid.NewGuid());

        var response = await client.PostAsJsonAsync(
            "/api/v1/auth/password-reset-codes", new { userId = Guid.NewGuid() });

        Assert.Equal(expected, response.StatusCode);
    }

    [Theory]
    [InlineData("{\"email\":\"a@example.com\",\"code\":\"12345\",\"newPassword\":\"x\"}")]
    [InlineData("{\"email\":\"a@example.com\",\"code\":\"12a456\",\"newPassword\":\"x\"}")]
    [InlineData("{\"email\":\"a@example.com\",\"newPassword\":\"x\"}")]
    [InlineData("{\"email\":\"nope\",\"code\":\"123456\",\"newPassword\":\"x\"}")]
    public async Task ResetPassword_RejectsInvalidInputBeforeCallingService(string json)
    {
        var auth = new RecordingAuthService();
        using var factory = new AuthApiFactory(auth);
        using var client = factory.CreateClient();
        using var body = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/v1/auth/reset-password", body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, auth.Calls);
    }

    [Fact]
    public async Task ResetPassword_ReportsAWrongCodeUnderTheCodeField()
    {
        var auth = new RecordingAuthService { ChangeResult = PasswordChangeResult.ProofRejected };
        using var factory = new AuthApiFactory(auth);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/reset-password",
            new { email = "a@example.com", code = "123456", newPassword = "New-password-123" });

        await AssertFieldErrorAsync(response, "code");
    }

    [Fact]
    public async Task ResetPassword_ReturnsTheNewSession()
    {
        var auth = new RecordingAuthService { ChangeResult = new PasswordChangeResult(Session, false, []) };
        using var factory = new AuthApiFactory(auth);
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/auth/reset-password",
            new { email = "a@example.com", code = "123456", newPassword = "New-password-123" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal("refresh", body.RootElement.GetProperty("refreshToken").GetString());
    }

    [Fact]
    public async Task ChangePassword_ChangesTheCallersPassword()
    {
        var userId = Guid.NewGuid();
        var auth = new RecordingAuthService { ChangeResult = new PasswordChangeResult(Session, false, []) };
        using var factory = new AuthApiFactory(auth);
        using var client = CreateAuthenticatedClient(factory, userId);

        var response = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = "Old-password-123", newPassword = "New-password-456" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal((userId, "Old-password-123", "New-password-456"), auth.ChangeRequest);
    }

    [Theory]
    [InlineData(true, "currentPassword")]
    [InlineData(false, "newPassword")]
    public async Task ChangePassword_ReportsWhichPasswordWasRejected(bool rejected, string field)
    {
        var auth = new RecordingAuthService
        {
            ChangeResult = rejected ? PasswordChangeResult.ProofRejected : new PasswordChangeResult(null, false, ["Too short."])
        };
        using var factory = new AuthApiFactory(auth);
        using var client = CreateAuthenticatedClient(factory, Guid.NewGuid());

        var response = await client.PostAsJsonAsync("/api/v1/auth/change-password",
            new { currentPassword = "a", newPassword = "b" });

        await AssertFieldErrorAsync(response, field);
    }

    private static async Task AssertFieldErrorAsync(HttpResponseMessage response, string field)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(problem.RootElement.GetProperty("errors").TryGetProperty(field, out _));
    }

    private static HttpClient CreateAuthenticatedClient(AuthApiFactory factory, Guid userId)
    {
        var token = new JwtSecurityToken(
            issuer: "FamilyNest", audience: "FamilyNest.Mobile",
            claims: [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString())],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)), SecurityAlgorithms.HmacSha256));
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", new JwtSecurityTokenHandler().WriteToken(token));
        return client;
    }

    private sealed class AuthApiFactory(IAuthService auth) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Jwt:SigningKey", SigningKey);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IAuthService>();
                services.AddSingleton(auth);
            });
        }
    }

    private sealed class RecordingAuthService : IAuthService
    {
        public int Calls { get; private set; }
        public (Guid Requester, Guid User)? CodeRequest { get; private set; }
        public (Guid User, string Current, string New)? ChangeRequest { get; private set; }
        public PasswordResetCodeResult CodeResult { get; init; } = new(PasswordResetCodeStatus.NotFamilyMember);
        public PasswordChangeResult ChangeResult { get; init; } = PasswordChangeResult.ProofRejected;

        public Task<PasswordResetCodeResult> CreatePasswordResetCodeAsync(
            Guid requesterId, Guid userId, CancellationToken cancellationToken)
        {
            Calls++;
            CodeRequest = (requesterId, userId);
            return Task.FromResult(CodeResult);
        }

        public Task<PasswordChangeResult> ResetPasswordAsync(
            string email, string code, string newPassword, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(ChangeResult);
        }

        public Task<PasswordChangeResult> ChangePasswordAsync(
            Guid userId, string currentPassword, string newPassword, CancellationToken cancellationToken)
        {
            Calls++;
            ChangeRequest = (userId, currentPassword, newPassword);
            return Task.FromResult(ChangeResult);
        }

        public Task<RegistrationResult> RegisterAsync(string email, string password, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<AuthSession?> LoginAsync(string email, string password, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task<AuthSession?> RefreshAsync(string refreshToken, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task LogoutAsync(string refreshToken, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
