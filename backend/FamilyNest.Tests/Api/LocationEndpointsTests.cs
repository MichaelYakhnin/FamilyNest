using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Encodings.Web;
using FamilyNest.Application.Locations;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FamilyNest.Tests.Api;

public sealed class LocationEndpointsTests
{
    private static readonly Guid UserId = Guid.Parse("a14b7a24-0211-47de-bd7d-667f3b8a4c51");

    [Theory]
    [InlineData(-90, -180)]
    [InlineData(90, 180)]
    [InlineData(32.11, 34.89)]
    public async Task Update_StoresValidCoordinatesForAuthenticatedUser(double latitude, double longitude)
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();
        var recordedAt = DateTimeOffset.Parse("2026-11-23T12:00:00+02:00");

        var response = await client.PostAsJsonAsync("/api/v1/location/update", new
        {
            latitude,
            longitude,
            accuracy = 10,
            batteryLevel = 83,
            recordedAt,
            userId = Guid.NewGuid()
        });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(UserId, factory.LocationService.UserId);
        Assert.Equal(new LocationUpdate(latitude, longitude, 10, 83, recordedAt),
            factory.LocationService.Update);
    }

    [Theory]
    [InlineData(-90.001, 0)]
    [InlineData(90.001, 0)]
    [InlineData(0, -180.001)]
    [InlineData(0, 180.001)]
    public async Task Update_RejectsOutOfRangeCoordinates(double latitude, double longitude)
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var response = await client.PostAsJsonAsync("/api/v1/location/update", new
        {
            latitude,
            longitude,
            accuracy = 10,
            batteryLevel = 83,
            recordedAt = "2026-11-23T12:00:00Z"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Null(factory.LocationService.Update);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public async Task Update_RejectsBatteryLevelsOutsidePercentRange(int batteryLevel)
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var response = await client.PostAsJsonAsync("/api/v1/location/update", new
        {
            latitude = 32.11,
            longitude = 34.89,
            accuracy = 10,
            batteryLevel,
            recordedAt = "2026-11-23T12:00:00Z"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(factory.LocationService.Update);
    }

    [Fact]
    public async Task Update_RejectsMissingFields()
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var response = await client.PostAsJsonAsync("/api/v1/location/update", new
        {
            longitude = 34.89,
            accuracy = 10,
            batteryLevel = 83,
            recordedAt = "2026-11-23T12:00:00Z"
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(factory.LocationService.Update);
    }

    [Theory]
    [InlineData("{\"latitude\":\"wrong\",\"longitude\":34.89,\"accuracy\":10,\"batteryLevel\":83,\"recordedAt\":\"2026-11-23T12:00:00Z\"}")]
    [InlineData("{\"latitude\":32.11,\"longitude\":34.89,\"accuracy\":10,\"batteryLevel\":83,\"recordedAt\":\"not-a-date\"}")]
    public async Task Update_RejectsMalformedFields(string body)
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        var response = await client.PostAsync("/api/v1/location/update", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(factory.LocationService.Update);
    }

    [Fact]
    public async Task Update_RequiresAuthentication()
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync("/api/v1/location/update", new
        {
            latitude = 32.11,
            longitude = 34.89,
            accuracy = 10,
            batteryLevel = 83,
            recordedAt = "2026-11-23T12:00:00Z"
        });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(factory.LocationService.Update);
    }

    [Fact]
    public async Task Update_ReturnsConflictWhileSharingIsPaused()
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();
        factory.LocationService.Paused = true;

        var response = await client.PostAsJsonAsync("/api/v1/location/update", new
        {
            latitude = 32.11,
            longitude = 34.89,
            accuracy = 10,
            batteryLevel = 83,
            recordedAt = "2026-11-23T12:00:00Z"
        });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Null(factory.LocationService.Update);
    }

    [Fact]
    public async Task Sharing_CanBeReadPausedAndResumed()
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var initial = await client.GetFromJsonAsync<LocationSharingResponse>("/api/v1/location/sharing");
        var pause = await client.PutAsJsonAsync("/api/v1/location/sharing", new { paused = true });
        var paused = await pause.Content.ReadFromJsonAsync<LocationSharingResponse>();
        var resume = await client.PutAsJsonAsync("/api/v1/location/sharing", new { paused = false });
        var resumed = await resume.Content.ReadFromJsonAsync<LocationSharingResponse>();

        Assert.Equal(new LocationSharingResponse(false, null), initial);
        Assert.Equal(HttpStatusCode.OK, pause.StatusCode);
        Assert.True(pause.Headers.CacheControl?.NoStore);
        Assert.Equal(new LocationSharingResponse(true, RecordingLocationService.PausedAt), paused);
        Assert.Equal(new LocationSharingResponse(false, null), resumed);
        Assert.Equal(UserId, factory.LocationService.UserId);
    }

    [Fact]
    public async Task Sharing_RequiresAuthenticationAndPausedValue()
    {
        using var factory = new LocationApiFactory();
        using var anonymous = factory.CreateClient();
        using var authenticated = factory.CreateAuthenticatedClient();

        var unauthorizedGet = await anonymous.GetAsync("/api/v1/location/sharing");
        var unauthorizedPut = await anonymous.PutAsJsonAsync("/api/v1/location/sharing", new { paused = true });
        var missing = await authenticated.PutAsJsonAsync("/api/v1/location/sharing", new { });

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedGet.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorizedPut.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Null(factory.LocationService.RequestedPaused);
    }

    [Fact]
    public async Task Latest_ReturnsLocationsForRequestedFamily()
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();
        var familyId = Guid.NewGuid();
        var expected = new LatestLocationResponse(
            UserId, 32.11, 34.89, 10, 83, DateTimeOffset.Parse("2026-11-23T12:00:00Z"));
        factory.LocationService.Locations = [expected];

        var response = await client.GetAsync($"/api/v1/location/latest?familyId={familyId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var actual = await response.Content.ReadFromJsonAsync<LatestLocationResponse[]>();
        Assert.NotNull(actual);
        Assert.Equal([expected], actual);
        Assert.Equal(UserId, factory.LocationService.UserId);
        Assert.Equal(familyId, factory.LocationService.FamilyId);
    }

    [Fact]
    public async Task Latest_ReturnsEmptyArrayWhenNoMemberHasALocation()
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();
        factory.LocationService.Locations = [];

        var response = await client.GetAsync($"/api/v1/location/latest?familyId={Guid.NewGuid()}");
        var actual = await response.Content.ReadFromJsonAsync<LatestLocationResponse[]>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotNull(actual);
        Assert.Empty(actual);
    }

    [Fact]
    public async Task Latest_ReturnsNotFoundWhenCallerIsNotAMember()
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();

        var response = await client.GetAsync($"/api/v1/location/latest?familyId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Latest_RequiresAuthenticationAndFamilyId()
    {
        using var factory = new LocationApiFactory();
        using var anonymous = factory.CreateClient();
        using var authenticated = factory.CreateAuthenticatedClient();

        var unauthorized = await anonymous.GetAsync($"/api/v1/location/latest?familyId={Guid.NewGuid()}");
        var invalid = await authenticated.GetAsync("/api/v1/location/latest");

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Null(factory.LocationService.FamilyId);
    }

    [Fact]
    public async Task History_ReturnsResultsForAnExact24HourWindow()
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();
        var familyId = Guid.NewGuid();
        var targetId = Guid.NewGuid();
        var from = DateTimeOffset.Parse("2026-11-23T12:00:00+02:00");
        var until = from.AddHours(24);
        var expected = new LocationHistoryResponse(targetId, 32.11, 34.89, 10, 83, from);
        factory.LocationService.History = [expected];

        var response = await client.GetAsync(HistoryUrl(familyId, targetId, from, until));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var actual = await response.Content.ReadFromJsonAsync<LocationHistoryResponse[]>();
        Assert.NotNull(actual);
        Assert.Equal([expected], actual);
        Assert.Equal(UserId, factory.LocationService.UserId);
        Assert.Equal(familyId, factory.LocationService.FamilyId);
        Assert.Equal(targetId, factory.LocationService.TargetUserId);
        Assert.Equal(from, factory.LocationService.From);
        Assert.Equal(until, factory.LocationService.Until);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(-1L)]
    [InlineData(864000000001L)]
    public async Task History_RejectsInvalidIntervals(long durationTicks)
    {
        using var factory = new LocationApiFactory();
        using var client = factory.CreateAuthenticatedClient();
        var from = DateTimeOffset.Parse("2026-11-23T12:00:00Z");

        var response = await client.GetAsync(
            HistoryUrl(Guid.NewGuid(), Guid.NewGuid(), from, from.AddTicks(durationTicks)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Null(factory.LocationService.TargetUserId);
    }

    [Fact]
    public async Task History_RequiresAuthenticationParametersAndMembership()
    {
        using var factory = new LocationApiFactory();
        using var anonymous = factory.CreateClient();
        using var authenticated = factory.CreateAuthenticatedClient();
        var from = DateTimeOffset.Parse("2026-11-23T12:00:00Z");
        var url = HistoryUrl(Guid.NewGuid(), Guid.NewGuid(), from, from.AddHours(1));

        var unauthorized = await anonymous.GetAsync(url);
        var missing = await authenticated.GetAsync("/api/v1/location/history");
        var notFound = await authenticated.GetAsync(url);

        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, missing.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, notFound.StatusCode);
    }

    private static string HistoryUrl(Guid familyId, Guid targetId, DateTimeOffset from, DateTimeOffset until) =>
        $"/api/v1/location/history?familyId={familyId}&userId={targetId}" +
        $"&from={Uri.EscapeDataString(from.ToString("O"))}&until={Uri.EscapeDataString(until.ToString("O"))}";

    private sealed class LocationApiFactory : WebApplicationFactory<Program>
    {
        public RecordingLocationService LocationService { get; } = new();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Jwt:SigningKey", "test-signing-key-with-at-least-32-bytes");
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<ILocationService>();
                services.AddSingleton<ILocationService>(LocationService);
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
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Test");
            return client;
        }
    }

    private sealed class RecordingLocationService : ILocationService
    {
        public Guid? UserId { get; private set; }
        public Guid? FamilyId { get; private set; }
        public Guid? TargetUserId { get; private set; }
        public DateTimeOffset? From { get; private set; }
        public DateTimeOffset? Until { get; private set; }
        public LocationUpdate? Update { get; private set; }
        public IReadOnlyList<LatestLocationResponse>? Locations { get; set; }
        public IReadOnlyList<LocationHistoryResponse>? History { get; set; }

        public bool Paused { get; set; }
        public bool? RequestedPaused { get; private set; }

        public Task<bool> StoreAsync(Guid userId, LocationUpdate location, CancellationToken cancellationToken)
        {
            UserId = userId;
            if (Paused)
            {
                return Task.FromResult(false);
            }

            Update = location;
            return Task.FromResult(true);
        }

        public Task<LocationSharingResponse> GetSharingAsync(Guid userId, CancellationToken cancellationToken)
        {
            UserId = userId;
            return Task.FromResult(new LocationSharingResponse(Paused, Paused ? PausedAt : null));
        }

        public Task<LocationSharingResponse> SetSharingPausedAsync(
            Guid userId,
            bool paused,
            CancellationToken cancellationToken)
        {
            UserId = userId;
            RequestedPaused = paused;
            Paused = paused;
            return Task.FromResult(new LocationSharingResponse(paused, paused ? PausedAt : null));
        }

        public static readonly DateTimeOffset PausedAt = DateTimeOffset.Parse("2026-12-05T10:00:00Z");

        public Task<IReadOnlyList<LatestLocationResponse>?> GetLatestAsync(
            Guid userId,
            Guid familyId,
            CancellationToken cancellationToken)
        {
            UserId = userId;
            FamilyId = familyId;
            return Task.FromResult(Locations);
        }

        public Task<IReadOnlyList<LocationHistoryResponse>?> GetHistoryAsync(
            Guid callerId,
            Guid familyId,
            Guid userId,
            DateTimeOffset from,
            DateTimeOffset until,
            CancellationToken cancellationToken)
        {
            UserId = callerId;
            FamilyId = familyId;
            TargetUserId = userId;
            From = from;
            Until = until;
            return Task.FromResult(History);
        }
    }

    private sealed class TestAuthHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        public const string SchemeName = "Test";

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
