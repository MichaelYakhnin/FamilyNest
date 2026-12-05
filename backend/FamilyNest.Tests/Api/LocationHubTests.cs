using System.Collections.Concurrent;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using FamilyNest.Application.Locations;
using FamilyNest.Application.Realtime;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace FamilyNest.Tests.Api;

public sealed class LocationHubTests
{
    private const string SigningKey = "test-signing-key-with-at-least-32-bytes";

    [Fact]
    public async Task Hub_DeliversEveryPointInSampleTrackToSubscribedFamily()
    {
        var familyId = Guid.NewGuid();
        var uploader = Guid.NewGuid();
        var subscriber = Guid.NewGuid();
        using var factory = new HubApiFactory(new Dictionary<Guid, Guid[]>
        {
            [uploader] = [familyId],
            [subscriber] = [familyId]
        });

        await using var connection = CreateConnection(factory, subscriber);
        var received = new ConcurrentQueue<LocationUpdatedEvent>();
        var delivered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var track = new[]
        {
            new LocationUpdate(
                32.0853, 34.7818, 5, 85,
                DateTimeOffset.Parse("2026-11-24T15:00:00Z")),
            new LocationUpdate(
                32.0858, 34.7823, 4, 84,
                DateTimeOffset.Parse("2026-11-24T15:01:00Z")),
            new LocationUpdate(
                32.0864, 34.7831, 6, 82,
                DateTimeOffset.Parse("2026-11-24T15:02:00Z"))
        };

        using var subscription = connection.On<LocationUpdatedEvent>(
            "LocationUpdated",
            item =>
            {
                received.Enqueue(item);
                if (received.Count == track.Length)
                {
                    delivered.TrySetResult(true);
                }
            });

        await connection.StartAsync();
        await connection.InvokeAsync("JoinFamily", familyId);

        using var scope = factory.Services.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IRealtimePublisher>();
        foreach (var point in track)
        {
            await publisher.LocationUpdatedAsync(uploader, point, CancellationToken.None);
        }

        await delivered.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(
            track.Select(point => new LocationUpdatedEvent(
                familyId,
                uploader,
                point.Latitude,
                point.Longitude,
                point.Accuracy,
                point.BatteryLevel,
                point.RecordedAt.ToUniversalTime())),
            received);
    }

    [Fact]
    public async Task Hub_DeliversOnlyToAuthorizedSubscribedFamiliesWithinFiveSeconds()
    {
        var familyA = Guid.NewGuid();
        var familyB = Guid.NewGuid();
        var familyC = Guid.NewGuid();
        var uploader = Guid.NewGuid();
        var subscriberA = Guid.NewGuid();
        var subscriberB = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        using var factory = new HubApiFactory(new Dictionary<Guid, Guid[]>
        {
            [uploader] = [familyA, familyB],
            [subscriberA] = [familyA],
            [subscriberB] = [familyB],
            [outsider] = [familyC]
        });

        await using var a = CreateConnection(factory, subscriberA);
        await using var b = CreateConnection(factory, subscriberB);
        await using var c = CreateConnection(factory, outsider);
        var receivedA = new TaskCompletionSource<LocationUpdatedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        var receivedB = new TaskCompletionSource<LocationUpdatedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        var receivedC = new TaskCompletionSource<LocationUpdatedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subA = a.On<LocationUpdatedEvent>("LocationUpdated", item => receivedA.TrySetResult(item));
        using var subB = b.On<LocationUpdatedEvent>("LocationUpdated", item => receivedB.TrySetResult(item));
        using var subC = c.On<LocationUpdatedEvent>("LocationUpdated", item => receivedC.TrySetResult(item));

        await Task.WhenAll(a.StartAsync(), b.StartAsync(), c.StartAsync());
        await a.InvokeAsync("JoinFamily", familyA);
        await b.InvokeAsync("JoinFamily", familyB);
        await c.InvokeAsync("JoinFamily", familyC);
        await Assert.ThrowsAsync<HubException>(() => c.InvokeAsync("JoinFamily", familyA));

        using var scope = factory.Services.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IRealtimePublisher>();
        var recordedAt = DateTimeOffset.Parse("2026-11-23T12:00:00+02:00");
        var update = new LocationUpdate(32.11, 34.89, 10, 83, recordedAt);
        await publisher.LocationUpdatedAsync(uploader, update, CancellationToken.None);

        var first = await receivedA.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = await receivedB.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(new LocationUpdatedEvent(familyA, uploader, 32.11, 34.89, 10, 83, recordedAt.ToUniversalTime()), first);
        Assert.Equal(new LocationUpdatedEvent(familyB, uploader, 32.11, 34.89, 10, 83, recordedAt.ToUniversalTime()), second);
        await Task.Delay(300);
        Assert.False(receivedC.Task.IsCompleted);

        var joined = new TaskCompletionSource<FamilyMemberEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var memberSub = a.On<FamilyMemberEvent>("MemberJoined", item => joined.TrySetResult(item));
        await publisher.MemberJoinedAsync(familyA, uploader, recordedAt, CancellationToken.None);
        Assert.Equal(new FamilyMemberEvent(familyA, uploader, recordedAt.ToUniversalTime()),
            await joined.Task.WaitAsync(TimeSpan.FromSeconds(5)));

        var afterLeaving = new TaskCompletionSource<FamilyMemberEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var afterLeaveSub = a.On<FamilyMemberEvent>("MemberJoined", item => afterLeaving.TrySetResult(item));
        await a.InvokeAsync("LeaveFamily", familyA);
        await publisher.MemberJoinedAsync(familyA, uploader, recordedAt, CancellationToken.None);
        await Task.Delay(300);
        Assert.False(afterLeaving.Task.IsCompleted);
    }

    [Fact]
    public async Task Hub_DeliversSharingPausedToSubscribedFamilyOnly()
    {
        var familyId = Guid.NewGuid();
        var otherFamilyId = Guid.NewGuid();
        var member = Guid.NewGuid();
        var subscriber = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        using var factory = new HubApiFactory(new Dictionary<Guid, Guid[]>
        {
            [member] = [familyId],
            [subscriber] = [familyId],
            [outsider] = [otherFamilyId]
        });

        await using var a = CreateConnection(factory, subscriber);
        await using var b = CreateConnection(factory, outsider);
        var receivedA = new TaskCompletionSource<FamilyMemberEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        var receivedB = new TaskCompletionSource<FamilyMemberEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var subA = a.On<FamilyMemberEvent>("SharingPaused", item => receivedA.TrySetResult(item));
        using var subB = b.On<FamilyMemberEvent>("SharingPaused", item => receivedB.TrySetResult(item));
        await Task.WhenAll(a.StartAsync(), b.StartAsync());
        await a.InvokeAsync("JoinFamily", familyId);
        await b.InvokeAsync("JoinFamily", otherFamilyId);

        using var scope = factory.Services.CreateScope();
        var publisher = scope.ServiceProvider.GetRequiredService<IRealtimePublisher>();
        var pausedAt = DateTimeOffset.Parse("2026-12-05T12:00:00+02:00");
        await publisher.SharingPausedAsync(member, pausedAt, CancellationToken.None);

        Assert.Equal(new FamilyMemberEvent(familyId, member, pausedAt.ToUniversalTime()),
            await receivedA.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await Task.Delay(300);
        Assert.False(receivedB.Task.IsCompleted);
    }

    [Fact]
    public async Task Hub_RequiresAuthenticationAndLimitsQueryTokensToHubGetRequests()
    {
        using var factory = new HubApiFactory(new Dictionary<Guid, Guid[]>());
        using var client = factory.CreateClient();
        var token = CreateToken(Guid.NewGuid());

        var anonymous = await client.PostAsync("/hubs/location/negotiate?negotiateVersion=1", null);
        var queryNegotiate = await client.PostAsync(
            $"/hubs/location/negotiate?negotiateVersion=1&access_token={Uri.EscapeDataString(token)}", null);
        var queryApi = await client.GetAsync(
            $"/api/v1/families?access_token={Uri.EscapeDataString(token)}");
        var hubGet = await client.GetAsync($"/hubs/location?access_token={Uri.EscapeDataString(token)}");
        using var conflicting = new HttpRequestMessage(
            HttpMethod.Get, $"/hubs/location?access_token={Uri.EscapeDataString(token)}");
        conflicting.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "invalid");
        var conflictingResponse = await client.SendAsync(conflicting);

        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, queryNegotiate.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, queryApi.StatusCode);
        Assert.NotEqual(HttpStatusCode.Unauthorized, hubGet.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, conflictingResponse.StatusCode);
    }

    private static HubConnection CreateConnection(HubApiFactory factory, Guid userId) =>
        new HubConnectionBuilder()
            .WithUrl("http://localhost/hubs/location", options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(CreateToken(userId));
            })
            .Build();

    private static string CreateToken(Guid userId)
    {
        var token = new JwtSecurityToken(
            issuer: "FamilyNest",
            audience: "FamilyNest.Mobile",
            claims: [new Claim(JwtRegisteredClaimNames.Sub, userId.ToString())],
            expires: DateTime.UtcNow.AddMinutes(10),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
                SecurityAlgorithms.HmacSha256));
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private sealed class HubApiFactory(Dictionary<Guid, Guid[]> memberships) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Jwt:SigningKey", SigningKey);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IFamilyMembershipReader>();
                services.AddSingleton<IFamilyMembershipReader>(new TestMembershipReader(memberships));
            });
        }
    }

    private sealed class TestMembershipReader(Dictionary<Guid, Guid[]> memberships) : IFamilyMembershipReader
    {
        public Task<bool> IsMemberAsync(Guid userId, Guid familyId, CancellationToken cancellationToken) =>
            Task.FromResult(memberships.TryGetValue(userId, out var families) && families.Contains(familyId));

        public Task<IReadOnlyList<Guid>> GetFamilyIdsAsync(Guid userId, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<Guid>>(
                memberships.TryGetValue(userId, out var families) ? families : []);
    }
}
