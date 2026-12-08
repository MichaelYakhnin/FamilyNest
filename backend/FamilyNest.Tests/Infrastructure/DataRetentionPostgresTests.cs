using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using FamilyNest.Infrastructure.Retention;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace FamilyNest.Tests.Infrastructure;

public sealed class DataRetentionPostgresTests
{
    [PostgresFact]
    public async Task PruneAsync_DeletesOldData_KeepsLastKnownLocationAndPlaceState()
    {
        var connectionString = Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES")!;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite())
            .Options;
        await using var db = new ApplicationDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var now = DateTimeOffset.UtcNow;
        var active = Guid.NewGuid();   // Shares today; has old history too.
        var inactive = Guid.NewGuid(); // Stopped sharing 40 days ago.
        var familyId = Guid.NewGuid();
        var home = Guid.NewGuid();
        var school = Guid.NewGuid();
        db.Users.AddRange(
            new User { Id = active, UserName = active.ToString() },
            new User { Id = inactive, UserName = inactive.ToString() });
        db.Families.Add(new Family { Id = familyId, Name = "Retention test", CreatedAt = now });
        db.Places.AddRange(NewPlace(home, familyId, now), NewPlace(school, familyId, now));

        var activeOld = NewSnapshot(active, now.AddDays(-31));
        var activeRecent = NewSnapshot(active, now.AddDays(-29));
        var activeLatest = NewSnapshot(active, now);
        var inactiveOld = NewSnapshot(inactive, now.AddDays(-45));
        var inactiveLast = NewSnapshot(inactive, now.AddDays(-40));
        db.LocationSnapshots.AddRange(activeOld, activeRecent, activeLatest, inactiveOld, inactiveLast);

        // At home for 40 days: the old "entered" is still the current state.
        var homeEntered = NewEvent(active, home, GeofenceEventType.Entered, now.AddDays(-40));
        // School: old visit (both old), then a recent one.
        var schoolOldEntered = NewEvent(active, school, GeofenceEventType.Entered, now.AddDays(-35));
        var schoolOldExited = NewEvent(active, school, GeofenceEventType.Exited, now.AddDays(-34));
        var schoolRecent = NewEvent(active, school, GeofenceEventType.Entered, now.AddDays(-2));
        db.GeofenceEvents.AddRange(homeEntered, schoolOldEntered, schoolOldExited, schoolRecent);

        var expiredToken = NewToken(active, expiresAt: now.AddDays(-8), revokedAt: null);
        var revokedToken = NewToken(active, expiresAt: now.AddDays(20), revokedAt: now.AddDays(-8));
        var justRevoked = NewToken(active, expiresAt: now.AddDays(29), revokedAt: now.AddDays(-1));
        var liveToken = NewToken(active, expiresAt: now.AddDays(30), revokedAt: null);
        db.RefreshTokens.AddRange(expiredToken, revokedToken, justRevoked, liveToken);

        var oldInvitation = NewInvitation(familyId, now.AddDays(-8));
        var openInvitation = NewInvitation(familyId, now.AddDays(2));
        db.FamilyInvitations.AddRange(oldInvitation, openInvitation);
        await db.SaveChangesAsync();

        var service = new DataRetentionService(
            db, Options.Create(new DataRetentionOptions { LocationHistoryDays = 30 }));
        await service.PruneAsync(now, CancellationToken.None);

        var snapshotIds = await db.LocationSnapshots.AsNoTracking()
            .Where(item => item.UserId == active || item.UserId == inactive)
            .Select(item => item.Id).ToListAsync();
        Assert.Equal(
            new[] { activeRecent.Id, activeLatest.Id, inactiveLast.Id }.Order(),
            snapshotIds.Order());

        var eventIds = await db.GeofenceEvents.AsNoTracking()
            .Where(item => item.UserId == active)
            .Select(item => item.Id).ToListAsync();
        Assert.Equal(new[] { homeEntered.Id, schoolRecent.Id }.Order(), eventIds.Order());

        var tokenIds = await db.RefreshTokens.AsNoTracking()
            .Where(item => item.UserId == active)
            .Select(item => item.Id).ToListAsync();
        Assert.Equal(new[] { justRevoked.Id, liveToken.Id }.Order(), tokenIds.Order());

        var invitationIds = await db.FamilyInvitations.AsNoTracking()
            .Where(item => item.FamilyId == familyId)
            .Select(item => item.Id).ToListAsync();
        Assert.Equal([openInvitation.Id], invitationIds);
    }

    private static Place NewPlace(Guid id, Guid familyId, DateTimeOffset now) =>
        new()
        {
            Id = id,
            FamilyId = familyId,
            Name = id.ToString(),
            Location = new Point(0, 0) { SRID = 4326 },
            RadiusMeters = 100,
            CreatedAt = now,
            UpdatedAt = now
        };

    private static LocationSnapshot NewSnapshot(Guid userId, DateTimeOffset recordedAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Location = new Point(0, 0) { SRID = 4326 },
            Accuracy = 5,
            BatteryLevel = 80,
            RecordedAt = recordedAt
        };

    private static GeofenceEvent NewEvent(
        Guid userId, Guid placeId, GeofenceEventType type, DateTimeOffset occurredAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            PlaceId = placeId,
            EventType = type,
            OccurredAt = occurredAt
        };

    private static RefreshToken NewToken(
        Guid userId, DateTimeOffset expiresAt, DateTimeOffset? revokedAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = Guid.NewGuid().ToString("N"),
            CreatedAt = expiresAt.AddDays(-30),
            ExpiresAt = expiresAt,
            RevokedAt = revokedAt
        };

    private static FamilyInvitation NewInvitation(Guid familyId, DateTimeOffset expiresAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            Token = Guid.NewGuid().ToString("N"),
            FamilyId = familyId,
            ExpiresAt = expiresAt
        };
}
