using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FamilyNest.Api.Endpoints;
using FamilyNest.Application.Families;
using FamilyNest.Application.Realtime;
using FamilyNest.Infrastructure.Data;
using FamilyNest.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyNest.Tests.Api;

public sealed class RealtimePostgresTests
{
    [PostgresFact]
    public async Task UploadAndJoin_PublishToSubscribedFamilyWithinFiveSeconds()
    {
        var connectionString = Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES")!;
        using var factory = new DatabaseApiFactory(connectionString);
        using var client = factory.CreateClient();
        var userIds = new List<Guid>();
        Guid? familyId = null;
        try
        {
            var owner = await RegisterAsync(client, userIds);
            var member = await RegisterAsync(client, userIds);
            var ownerId = userIds[0];
            var memberId = userIds[1];
            using var ownerClient = AuthenticatedClient(factory, owner.AccessToken);
            using var memberClient = AuthenticatedClient(factory, member.AccessToken);

            var create = await ownerClient.PostAsJsonAsync("/api/v1/families", new { name = "Realtime test" });
            Assert.Equal(HttpStatusCode.Created, create.StatusCode);
            var family = await create.Content.ReadFromJsonAsync<FamilyResponse>();
            Assert.NotNull(family);
            familyId = family.Id;

            await using var connection = new HubConnectionBuilder()
                .WithUrl("http://localhost/hubs/location", options =>
                {
                    options.Transports = HttpTransportType.LongPolling;
                    options.HttpMessageHandlerFactory = _ => factory.Server.CreateHandler();
                    options.AccessTokenProvider = () => Task.FromResult<string?>(owner.AccessToken);
                })
                .Build();
            var joined = new TaskCompletionSource<FamilyMemberEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
            var received = new TaskCompletionSource<LocationUpdatedEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
            using var memberSubscription = connection.On<FamilyMemberEvent>("MemberJoined", item => joined.TrySetResult(item));
            using var locationSubscription = connection.On<LocationUpdatedEvent>("LocationUpdated", item => received.TrySetResult(item));
            await connection.StartAsync();
            await connection.InvokeAsync("JoinFamily", family.Id);

            var inviteResponse = await ownerClient.PostAsync($"/api/v1/families/{family.Id}/invite", null);
            Assert.Equal(HttpStatusCode.OK, inviteResponse.StatusCode);
            var invite = await inviteResponse.Content.ReadFromJsonAsync<FamilyInvitationResponse>();
            Assert.NotNull(invite);
            var joinResponse = await memberClient.PostAsJsonAsync("/api/v1/families/join", new { token = invite.Token });
            Assert.Equal(HttpStatusCode.OK, joinResponse.StatusCode);
            var joinedEvent = await joined.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(family.Id, joinedEvent.FamilyId);
            Assert.Equal(memberId, joinedEvent.UserId);
            Assert.NotEqual(ownerId, joinedEvent.UserId);

            var recordedAt = DateTimeOffset.Parse("2026-11-23T12:00:00Z");
            var stopwatch = Stopwatch.StartNew();
            var upload = await memberClient.PostAsJsonAsync("/api/v1/location/update", new
            {
                latitude = 32.11,
                longitude = 34.89,
                accuracy = 10,
                batteryLevel = 83,
                recordedAt
            });
            Assert.Equal(HttpStatusCode.NoContent, upload.StatusCode);
            var location = await received.Task.WaitAsync(TimeSpan.FromSeconds(5));
            stopwatch.Stop();
            Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(5), $"Delivery took {stopwatch.Elapsed}.");
            Assert.Equal(new LocationUpdatedEvent(family.Id, memberId, 32.11, 34.89, 10, 83, recordedAt), location);
        }
        finally
        {
            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            if (familyId is { } id)
            {
                await db.Families.Where(item => item.Id == id).ExecuteDeleteAsync();
            }

            await db.Users.Where(item => userIds.Contains(item.Id)).ExecuteDeleteAsync();
        }
    }

    private static async Task<AuthSessionResponse> RegisterAsync(HttpClient client, List<Guid> userIds)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/register", new
        {
            email = $"{Guid.NewGuid():N}@example.test",
            password = "StrongPassword!123"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var session = await response.Content.ReadFromJsonAsync<AuthSessionResponse>();
        Assert.NotNull(session);
        var sub = new JwtSecurityTokenHandler().ReadJwtToken(session.AccessToken).Subject;
        userIds.Add(Guid.Parse(sub));
        return session;
    }

    private static HttpClient AuthenticatedClient(DatabaseApiFactory factory, string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }

    private sealed class DatabaseApiFactory(string connectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Jwt:SigningKey", "test-signing-key-with-at-least-32-bytes");
            builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
        }
    }
}
