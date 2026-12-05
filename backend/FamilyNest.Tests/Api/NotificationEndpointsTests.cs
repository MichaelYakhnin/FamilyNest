using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Encodings.Web;
using FamilyNest.Application.Locations;
using FamilyNest.Application.Notifications;
using FamilyNest.Application.Realtime;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FamilyNest.Tests.Api;

public sealed class NotificationEndpointsTests
{
    private static readonly Guid UserId = Guid.Parse("a14b7a24-0211-47de-bd7d-667f3b8a4c51");

    [Fact]
    public async Task RegisterDevice_DoesNotEchoThePushToken()
    {
        using var factory = new NotificationApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var response = await client.PostAsJsonAsync("/api/v1/notifications/devices", new
        {
            platform = "iOS",
            token = "secret-device-token"
        });
        var body = await response.Content.ReadAsStringAsync();
        var registration = await response.Content.ReadFromJsonAsync<DeviceRegistrationResponse>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.NotNull(registration);
        Assert.Equal("iOS", registration.Platform);
        Assert.DoesNotContain("secret-device-token", body, StringComparison.Ordinal);
        Assert.Equal(UserId, factory.NotificationService.RegisteredUserId);
        Assert.Equal("secret-device-token", factory.NotificationService.RegisteredToken);
    }

    [Theory]
    [InlineData("unknown", "token")]
    [InlineData("Android", " ")]
    public async Task RegisterDevice_RejectsInvalidPlatformOrToken(string platform, string token)
    {
        using var factory = new NotificationApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var response = await client.PostAsJsonAsync("/api/v1/notifications/devices", new
        {
            platform,
            token
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(factory.NotificationService.RegisteredToken);
    }

    [Fact]
    public async Task Sos_RequiresAuthenticationAndPublishesToFamilyGroups()
    {
        using var factory = new NotificationApiFactory();
        using var anonymous = factory.CreateClient();
        using var authenticated = factory.CreateAuthenticatedClient();

        var unauthorized = await anonymous.PostAsync("/api/v1/notifications/sos", content: null);
        var accepted = await authenticated.PostAsync("/api/v1/notifications/sos", content: null);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, accepted.StatusCode);
        Assert.Equal(UserId, factory.NotificationService.SosUserId);
        Assert.Equal(UserId, Assert.Single(factory.RealtimePublisher.SosAlerts).UserId);
    }

    private sealed class NotificationApiFactory : WebApplicationFactory<Program>
    {
        public RecordingNotificationService NotificationService { get; } = new();
        public RecordingRealtimePublisher RealtimePublisher { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Jwt:SigningKey", "test-signing-key-with-at-least-32-bytes");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<INotificationService>();
                services.AddSingleton<INotificationService>(NotificationService);
                services.RemoveAll<IRealtimePublisher>();
                services.AddSingleton<IRealtimePublisher>(RealtimePublisher);
                services.AddAuthentication(options =>
                    {
                        options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                        options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                    })
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(
                        TestAuthHandler.SchemeName, _ => { });
            });
        }

        public HttpClient CreateAuthenticatedClient()
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(TestAuthHandler.SchemeName);
            return client;
        }
    }

    private sealed class RecordingNotificationService : INotificationService
    {
        public Guid? RegisteredUserId { get; private set; }
        public string? RegisteredToken { get; private set; }
        public Guid? SosUserId { get; private set; }

        public Task<DeviceRegistrationResponse> RegisterDeviceAsync(
            Guid userId,
            string platform,
            string token,
            CancellationToken cancellationToken)
        {
            RegisteredUserId = userId;
            RegisteredToken = token;
            return Task.FromResult(new DeviceRegistrationResponse(Guid.NewGuid(), platform, DateTimeOffset.UtcNow));
        }

        public Task<bool> RemoveDeviceAsync(
            Guid userId,
            Guid deviceId,
            CancellationToken cancellationToken) =>
            Task.FromResult(true);

        public Task RecordBatteryLevelAsync(Guid userId, int batteryLevel, CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task QueueFamilyNotificationsAsync(
            IReadOnlyCollection<FamilyNotificationRequest> notifications,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task QueueSosAsync(Guid userId, CancellationToken cancellationToken)
        {
            SosUserId = userId;
            return Task.CompletedTask;
        }
    }

    private sealed class RecordingRealtimePublisher : IRealtimePublisher
    {
        public List<(Guid UserId, DateTimeOffset OccurredAt)> SosAlerts { get; } = [];

        public Task LocationUpdatedAsync(
            Guid userId,
            LocationUpdate location,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task MemberJoinedAsync(
            Guid familyId,
            Guid userId,
            DateTimeOffset joinedAt,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SharingPausedAsync(
            Guid userId,
            DateTimeOffset pausedAt,
            CancellationToken cancellationToken) =>
            Task.CompletedTask;

        public Task SOSActivatedAsync(
            Guid userId,
            DateTimeOffset occurredAt,
            CancellationToken cancellationToken)
        {
            SosAlerts.Add((userId, occurredAt));
            return Task.CompletedTask;
        }
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "NotificationTest";

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Request.Headers.Authorization != SchemeName)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
                [new Claim(ClaimTypes.NameIdentifier, UserId.ToString())],
                SchemeName);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
        }
    }
}
