using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using FamilyNest.Application.Places;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using FamilyNest.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace FamilyNest.Tests.Api;

public sealed class PlaceEndpointsTests
{
    private const string SigningKey = "test-signing-key-with-at-least-32-bytes";

    [Theory]
    [InlineData("{\"familyId\":\"00000000-0000-0000-0000-000000000000\",\"name\":\"Home\",\"latitude\":0,\"longitude\":0,\"radiusMeters\":1}")]
    [InlineData("{\"name\":\"Home\",\"latitude\":0,\"longitude\":0,\"radiusMeters\":1}")]
    [InlineData("{\"familyId\":\"11111111-1111-1111-1111-111111111111\",\"name\":\"  \",\"latitude\":0,\"longitude\":0,\"radiusMeters\":1}")]
    [InlineData("{\"familyId\":\"11111111-1111-1111-1111-111111111111\",\"name\":\"Home\",\"latitude\":91,\"longitude\":0,\"radiusMeters\":1}")]
    [InlineData("{\"familyId\":\"11111111-1111-1111-1111-111111111111\",\"name\":\"Home\",\"latitude\":0,\"longitude\":-181,\"radiusMeters\":1}")]
    [InlineData("{\"familyId\":\"11111111-1111-1111-1111-111111111111\",\"name\":\"Home\",\"latitude\":0,\"longitude\":0,\"radiusMeters\":0}")]
    [InlineData("{\"familyId\":\"11111111-1111-1111-1111-111111111111\",\"name\":\"Home\",\"latitude\":0,\"longitude\":0}")]
    public async Task Create_RejectsInvalidInputBeforeCallingService(string json)
    {
        using var factory = new PlaceApiFactory(null);
        using var client = CreateAuthenticatedClient(factory, Guid.NewGuid());
        using var body = new StringContent(json, Encoding.UTF8, "application/json");
        var response = await client.PostAsync("/api/v1/places", body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Routes_RequireAuthenticationAndListRequiresFamilyId()
    {
        using var factory = new PlaceApiFactory(null);
        using var anonymous = factory.CreateClient();
        using var authenticated = CreateAuthenticatedClient(factory, Guid.NewGuid());
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.GetAsync($"/api/v1/places?familyId={Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync("/api/v1/places", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PutAsJsonAsync($"/api/v1/places/{Guid.NewGuid()}", new { })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.DeleteAsync($"/api/v1/places/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await authenticated.GetAsync("/api/v1/places")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await authenticated.PutAsJsonAsync($"/api/v1/places/{Guid.NewGuid()}",
                new { name = "Home", latitude = 0, longitude = 0, radiusMeters = -1 })).StatusCode);
    }

    [Fact]
    public async Task OpenApi_ContainsPlacesOperations()
    {
        using var factory = new PlaceApiFactory(null);
        using var client = factory.CreateClient();
        using var response = await client.GetAsync("/openapi/v1.json");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        var root = document.RootElement;
        var paths = root.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/v1/places").TryGetProperty("get", out _));
        Assert.True(paths.GetProperty("/api/v1/places").TryGetProperty("post", out _));
        Assert.True(paths.GetProperty("/api/v1/places/{id}").TryGetProperty("put", out _));
        Assert.True(paths.GetProperty("/api/v1/places/{id}").TryGetProperty("delete", out _));

        var bearer = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
        Assert.Equal("JWT", bearer.GetProperty("bearerFormat").GetString());

        var createPlace = paths.GetProperty("/api/v1/places").GetProperty("post");
        Assert.Contains(
            createPlace.GetProperty("security").EnumerateArray(),
            requirement => requirement.TryGetProperty("Bearer", out _));
        var jsonContent = createPlace.GetProperty("requestBody")
            .GetProperty("content")
            .EnumerateObject()
            .Single(content => content.Name.EndsWith("json", StringComparison.OrdinalIgnoreCase))
            .Value;
        Assert.True(jsonContent.TryGetProperty("example", out var placeExample), jsonContent.ToString());
        Assert.Equal(
            "Home",
            placeExample.GetProperty("name").GetString());
        Assert.False(paths.GetProperty("/api/v1/auth/login")
            .GetProperty("post").TryGetProperty("security", out _));

        using var scalar = await client.GetAsync("/scalar/v1");
        Assert.Equal(HttpStatusCode.OK, scalar.StatusCode);
        Assert.Contains("Scalar", await scalar.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [PostgresFact]
    public async Task Places_CrudIsRestrictedToFamilyMembersAndPersistsGeography()
    {
        var connectionString = Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES")!;
        using var factory = new PlaceApiFactory(connectionString);
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        var family = Guid.NewGuid();
        var otherFamily = Guid.NewGuid();
        var userIds = new[] { owner, member, outsider };
        var familyIds = new[] { family, otherFamily };
        var now = DateTimeOffset.UtcNow;
        try
        {
            db.Users.AddRange(userIds.Select(id => new User { Id = id, UserName = id.ToString() }));
            db.Families.AddRange(
                new Family { Id = family, Name = "First", CreatedAt = now },
                new Family { Id = otherFamily, Name = "Second", CreatedAt = now });
            db.FamilyMembers.AddRange(
                new FamilyMember { FamilyId = family, UserId = owner, JoinedAt = now },
                new FamilyMember { FamilyId = family, UserId = member, JoinedAt = now },
                new FamilyMember { FamilyId = otherFamily, UserId = outsider, JoinedAt = now });
            await db.SaveChangesAsync();

            using var ownerClient = CreateAuthenticatedClient(factory, owner);
            using var memberClient = CreateAuthenticatedClient(factory, member);
            using var outsiderClient = CreateAuthenticatedClient(factory, outsider);
            var input = new { familyId = family, name = " Home ", latitude = -90, longitude = 180, radiusMeters = 150 };
            Assert.Equal(HttpStatusCode.NotFound,
                (await outsiderClient.PostAsJsonAsync("/api/v1/places", input)).StatusCode);
            var createdResponse = await ownerClient.PostAsJsonAsync("/api/v1/places", input);
            Assert.Equal(HttpStatusCode.Created, createdResponse.StatusCode);
            Assert.True(createdResponse.Headers.CacheControl?.NoStore);
            var created = await createdResponse.Content.ReadFromJsonAsync<PlaceResponse>();
            Assert.NotNull(created);
            Assert.Equal(family, created.FamilyId);
            Assert.Equal("Home", created.Name);
            Assert.Equal(-90, created.Latitude);
            Assert.Equal(180, created.Longitude);
            Assert.Equal(150, created.RadiusMeters);
            Assert.Equal($"/api/v1/places/{created.Id}", createdResponse.Headers.Location?.OriginalString);

            var listResponse = await memberClient.GetAsync($"/api/v1/places?familyId={family}");
            Assert.Equal(HttpStatusCode.OK, listResponse.StatusCode);
            Assert.True(listResponse.Headers.CacheControl?.NoStore);
            var listed = await listResponse.Content.ReadFromJsonAsync<PlaceResponse[]>();
            Assert.NotNull(listed);
            var persisted = Assert.Single(listed);
            Assert.Equal(created.Id, persisted.Id);
            Assert.Equal(-90, persisted.Latitude);
            Assert.Equal(180, persisted.Longitude);
            Assert.Equal(HttpStatusCode.NotFound,
                (await outsiderClient.GetAsync($"/api/v1/places?familyId={family}")).StatusCode);
            var empty = await outsiderClient.GetFromJsonAsync<PlaceResponse[]>($"/api/v1/places?familyId={otherFamily}");
            Assert.NotNull(empty);
            Assert.Empty(empty);
            var otherPlace = await outsiderClient.PostAsJsonAsync("/api/v1/places",
                new { familyId = otherFamily, name = "Other", latitude = 1, longitude = 2, radiusMeters = 20 });
            Assert.Equal(HttpStatusCode.Created, otherPlace.StatusCode);
            var selected = await ownerClient.GetFromJsonAsync<PlaceResponse[]>($"/api/v1/places?familyId={family}");
            Assert.NotNull(selected);
            Assert.Equal(created.Id, Assert.Single(selected).Id);

            var replacement = new { name = " School ", latitude = 32.11, longitude = 34.89, radiusMeters = 250 };
            Assert.Equal(HttpStatusCode.NotFound,
                (await outsiderClient.PutAsJsonAsync($"/api/v1/places/{created.Id}", replacement)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await outsiderClient.DeleteAsync($"/api/v1/places/{created.Id}")).StatusCode);
            var update = await memberClient.PutAsJsonAsync($"/api/v1/places/{created.Id}", replacement);
            Assert.Equal(HttpStatusCode.OK, update.StatusCode);
            var updated = await update.Content.ReadFromJsonAsync<PlaceResponse>();
            Assert.NotNull(updated);
            Assert.Equal("School", updated.Name);
            Assert.Equal(32.11, updated.Latitude);
            Assert.Equal(34.89, updated.Longitude);
            Assert.Equal(250, updated.RadiusMeters);
            Assert.Equal(persisted.CreatedAt, updated.CreatedAt);
            Assert.True(updated.UpdatedAt >= updated.CreatedAt);

            db.GeofenceEvents.Add(new GeofenceEvent
            {
                Id = Guid.NewGuid(), PlaceId = created.Id, UserId = owner,
                EventType = GeofenceEventType.Entered, OccurredAt = now
            });
            await db.SaveChangesAsync();
            Assert.Equal(HttpStatusCode.NoContent,
                (await memberClient.DeleteAsync($"/api/v1/places/{created.Id}")).StatusCode);
            Assert.False(await db.GeofenceEvents.AnyAsync(item => item.PlaceId == created.Id));
            Assert.Equal(HttpStatusCode.NotFound,
                (await memberClient.DeleteAsync($"/api/v1/places/{created.Id}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound,
                (await ownerClient.PutAsJsonAsync($"/api/v1/places/{created.Id}", replacement)).StatusCode);
        }
        finally
        {
            await db.Families.Where(item => familyIds.Contains(item.Id)).ExecuteDeleteAsync();
            await db.Users.Where(item => userIds.Contains(item.Id)).ExecuteDeleteAsync();
        }
    }

    private static HttpClient CreateAuthenticatedClient(PlaceApiFactory factory, Guid userId)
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

    private sealed class PlaceApiFactory(string? connectionString) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseSetting("Jwt:SigningKey", SigningKey);
            if (connectionString is not null)
                builder.UseSetting("ConnectionStrings:DefaultConnection", connectionString);
            else
                builder.ConfigureServices(services =>
                {
                    services.RemoveAll<IPlaceService>();
                    services.AddSingleton<IPlaceService, UnexpectedPlaceService>();
                });
        }
    }

    private sealed class UnexpectedPlaceService : IPlaceService
    {
        public Task<IReadOnlyList<PlaceResponse>?> GetForFamilyAsync(Guid userId, Guid familyId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The service must not be called for invalid requests.");
        public Task<PlaceResponse?> CreateAsync(Guid userId, Guid familyId, PlaceDetails details, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The service must not be called for invalid requests.");
        public Task<PlaceResponse?> UpdateAsync(Guid userId, Guid placeId, PlaceDetails details, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The service must not be called for invalid requests.");
        public Task<bool> DeleteAsync(Guid userId, Guid placeId, CancellationToken cancellationToken) =>
            throw new InvalidOperationException("The service must not be called for invalid requests.");
    }
}
