using System.Security.Cryptography;
using System.Text;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using FamilyNest.Infrastructure.Families;
using FamilyNest.Infrastructure.Locations;
using FamilyNest.Infrastructure.Notifications;
using FamilyNest.Application.Locations;
using FamilyNest.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace FamilyNest.Tests.Infrastructure;

public sealed class LatestLocationPostgresTests
{
    [PostgresFact]
    public async Task GetLatest_ReturnsOnlyLatestLocationsFromSelectedFamily()
    {
        var connectionString = Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES")!;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite())
            .Options;
        await using var db = new ApplicationDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var caller = Guid.NewGuid();
        var member = Guid.NewGuid();
        var noLocation = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        var family = Guid.NewGuid();
        var otherFamily = Guid.NewGuid();
        var emptyFamily = Guid.NewGuid();
        var time = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
        var oldId = Guid.NewGuid();
        var latestId = Guid.NewGuid();
        var tiedId = Guid.NewGuid();

        db.Users.AddRange(
            NewUser(caller), NewUser(member), NewUser(noLocation), NewUser(outsider));
        db.Families.AddRange(
            new Family { Id = family, Name = "First", CreatedAt = time },
            new Family { Id = otherFamily, Name = "Second", CreatedAt = time },
            new Family { Id = emptyFamily, Name = "No locations", CreatedAt = time });
        db.FamilyMembers.AddRange(
            NewMembership(family, caller, time),
            NewMembership(family, member, time),
            NewMembership(family, noLocation, time),
            NewMembership(otherFamily, caller, time),
            NewMembership(otherFamily, outsider, time),
            NewMembership(emptyFamily, noLocation, time));
        db.LocationSnapshots.AddRange(
            NewSnapshot(Guid.NewGuid(), caller, 1, 2, time),
            NewSnapshot(oldId, member, 3, 4, time),
            NewSnapshot(latestId, member, 5, 6, time.AddMinutes(1)),
            NewSnapshot(tiedId, member, 7, 8, time.AddMinutes(1)),
            NewSnapshot(Guid.NewGuid(), outsider, 9, 10, time));
        await db.SaveChangesAsync();

        var service = new LocationService(
            db, NullLogger<LocationService>.Instance, new RecordingRealtimePublisher(),
            new NotificationService(db, Options.Create(new PushNotificationOptions())));
        var result = await service.GetLatestAsync(caller, family, CancellationToken.None);
        var otherResult = await service.GetLatestAsync(caller, otherFamily, CancellationToken.None);
        var emptyResult = await service.GetLatestAsync(noLocation, emptyFamily, CancellationToken.None);
        var forbidden = await service.GetLatestAsync(outsider, family, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        var callerLocation = Assert.Single(result, item => item.UserId == caller);
        Assert.Equal(2, callerLocation.Latitude);
        Assert.Equal(1, callerLocation.Longitude);
        var memberLocation = Assert.Single(result, item => item.UserId == member);
        Assert.Equal(time.AddMinutes(1), memberLocation.RecordedAt);
        var latestWinsTie = string.CompareOrdinal(latestId.ToString(), tiedId.ToString()) > 0;
        Assert.Equal(latestWinsTie ? 6 : 8, memberLocation.Latitude);
        Assert.Equal(latestWinsTie ? 5 : 7, memberLocation.Longitude);
        Assert.NotNull(otherResult);
        Assert.Equal(2, otherResult.Count);
        Assert.Contains(otherResult, item => item.UserId == outsider);
        Assert.DoesNotContain(otherResult, item => item.UserId == member);
        Assert.NotNull(emptyResult);
        Assert.Empty(emptyResult);
        Assert.Null(forbidden);
    }

    [PostgresFact]
    public async Task GetHistory_RespectsFamilyMembershipAndTimeBoundaries()
    {
        var connectionString = Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES")!;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite())
            .Options;
        await using var db = new ApplicationDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var caller = Guid.NewGuid();
        var target = Guid.NewGuid();
        var emptyMember = Guid.NewGuid();
        var outsider = Guid.NewGuid();
        var family = Guid.NewGuid();
        var otherFamily = Guid.NewGuid();
        var from = new DateTimeOffset(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);
        var until = from.AddHours(2);

        db.Users.AddRange(NewUser(caller), NewUser(target), NewUser(emptyMember), NewUser(outsider));
        db.Families.AddRange(
            new Family { Id = family, Name = "First", CreatedAt = from },
            new Family { Id = otherFamily, Name = "Second", CreatedAt = from });
        db.FamilyMembers.AddRange(
            NewMembership(family, caller, from),
            NewMembership(family, target, from),
            NewMembership(family, emptyMember, from),
            NewMembership(otherFamily, target, from),
            NewMembership(otherFamily, outsider, from));
        db.LocationSnapshots.AddRange(
            NewSnapshot(Guid.NewGuid(), target, 1, 2, from.AddSeconds(-1)),
            NewSnapshot(Guid.NewGuid(), target, 3, 4, from),
            NewSnapshot(Guid.NewGuid(), target, 5, 6, from.AddHours(1)),
            NewSnapshot(Guid.NewGuid(), target, 7, 8, until),
            NewSnapshot(Guid.NewGuid(), outsider, 9, 10, from));
        await db.SaveChangesAsync();

        var service = new LocationService(
            db, NullLogger<LocationService>.Instance, new RecordingRealtimePublisher(),
            new NotificationService(db, Options.Create(new PushNotificationOptions())));
        var result = await service.GetHistoryAsync(
            caller, family, target, from.ToOffset(TimeSpan.FromHours(2)),
            until.ToOffset(TimeSpan.FromHours(2)), CancellationToken.None);
        var empty = await service.GetHistoryAsync(caller, family, emptyMember, from, until, CancellationToken.None);
        var own = await service.GetHistoryAsync(caller, family, caller, from, until, CancellationToken.None);
        var outsiderCaller = await service.GetHistoryAsync(outsider, family, target, from, until, CancellationToken.None);
        var outsiderTarget = await service.GetHistoryAsync(caller, family, outsider, from, until, CancellationToken.None);
        var wrongFamily = await service.GetHistoryAsync(caller, otherFamily, target, from, until, CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        Assert.Equal(from, result[0].RecordedAt);
        Assert.Equal(4, result[0].Latitude);
        Assert.Equal(3, result[0].Longitude);
        Assert.Equal(target, result[0].UserId);
        Assert.Equal(from.AddHours(1), result[1].RecordedAt);
        Assert.Equal(6, result[1].Latitude);
        Assert.Equal(5, result[1].Longitude);
        Assert.NotNull(empty);
        Assert.Empty(empty);
        Assert.NotNull(own);
        Assert.Empty(own);
        Assert.Null(outsiderCaller);
        Assert.Null(outsiderTarget);
        Assert.Null(wrongFamily);
    }

    [PostgresFact]
    public async Task StoredLocationAndNewMembershipPublishOnlyAfterSuccessfulChanges()
    {
        var connectionString = Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES")!;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite())
            .Options;
        await using var db = new ApplicationDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var owner = Guid.NewGuid();
        var member = Guid.NewGuid();
        var family = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        const string invitationToken = "test-invitation-token";
        db.Users.AddRange(NewUser(owner), NewUser(member));
        db.Families.Add(new Family { Id = family, Name = "First", CreatedAt = now });
        db.FamilyMembers.Add(NewMembership(family, owner, now));
        db.FamilyInvitations.Add(new FamilyInvitation
        {
            Id = Guid.NewGuid(),
            FamilyId = family,
            Token = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(invitationToken))),
            ExpiresAt = now.AddHours(1)
        });
        await db.SaveChangesAsync();

        var publisher = new RecordingRealtimePublisher();
        var familyService = new FamilyService(db, publisher);
        var firstJoin = await familyService.JoinAsync(member, invitationToken, CancellationToken.None);
        var repeatedJoin = await familyService.JoinAsync(member, invitationToken, CancellationToken.None);
        Assert.NotNull(firstJoin);
        Assert.NotNull(repeatedJoin);
        var joined = Assert.Single(publisher.Members);
        Assert.Equal(family, joined.FamilyId);
        Assert.Equal(member, joined.UserId);

        var locationService = new LocationService(
            db, NullLogger<LocationService>.Instance, publisher,
            new NotificationService(db, Options.Create(new PushNotificationOptions())));
        var update = new LocationUpdate(32.11, 34.89, 10, 83, now);
        await locationService.StoreAsync(member, update, CancellationToken.None);
        var sent = Assert.Single(publisher.Locations);
        Assert.Equal(member, sent.UserId);
        Assert.Equal(update, sent.Location);

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            locationService.StoreAsync(Guid.NewGuid(), update, CancellationToken.None));
        Assert.Single(publisher.Locations);
    }

    [PostgresFact]
    public async Task PausedSharing_RejectsUploadsHidesLatestAndPublishesOnce()
    {
        var connectionString = Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES")!;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite())
            .Options;
        await using var db = new ApplicationDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var caller = Guid.NewGuid();
        var member = Guid.NewGuid();
        var family = Guid.NewGuid();
        var time = new DateTimeOffset(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
        db.Users.AddRange(NewUser(caller), NewUser(member));
        db.Families.Add(new Family { Id = family, Name = "First", CreatedAt = time });
        db.FamilyMembers.AddRange(
            NewMembership(family, caller, time),
            NewMembership(family, member, time));
        db.LocationSnapshots.Add(NewSnapshot(Guid.NewGuid(), member, 1, 2, time));
        await db.SaveChangesAsync();

        var publisher = new RecordingRealtimePublisher();
        var service = new LocationService(
            db, NullLogger<LocationService>.Instance, publisher,
            new NotificationService(db, Options.Create(new PushNotificationOptions())));

        var paused = await service.SetSharingPausedAsync(member, true, CancellationToken.None);
        var pausedAgain = await service.SetSharingPausedAsync(member, true, CancellationToken.None);
        var stored = await service.StoreAsync(
            member, new LocationUpdate(3, 4, 10, 80, time.AddMinutes(1)), CancellationToken.None);
        var latestWhilePaused = await service.GetLatestAsync(caller, family, CancellationToken.None);

        Assert.True(paused.Paused);
        Assert.NotNull(paused.PausedAt);
        Assert.Equal(paused, pausedAgain);
        Assert.False(stored);
        Assert.Empty(publisher.Locations);
        Assert.Equal(member, Assert.Single(publisher.SharingPauses).UserId);
        Assert.NotNull(latestWhilePaused);
        Assert.Empty(latestWhilePaused);

        var resumed = await service.SetSharingPausedAsync(member, false, CancellationToken.None);
        var latestAfterResume = await service.GetLatestAsync(caller, family, CancellationToken.None);

        Assert.Equal(new LocationSharingResponse(false, null), resumed);
        Assert.Equal(resumed, await service.GetSharingAsync(member, CancellationToken.None));
        Assert.Single(publisher.SharingPauses);
        Assert.Equal(member, Assert.Single(latestAfterResume!).UserId);
    }

    private static User NewUser(Guid id) =>
        new() { Id = id, UserName = id.ToString() };

    private static FamilyMember NewMembership(Guid familyId, Guid userId, DateTimeOffset joinedAt) =>
        new() { FamilyId = familyId, UserId = userId, JoinedAt = joinedAt };

    private static LocationSnapshot NewSnapshot(
        Guid id,
        Guid userId,
        double longitude,
        double latitude,
        DateTimeOffset recordedAt) =>
        new()
        {
            Id = id,
            UserId = userId,
            Location = new Point(longitude, latitude) { SRID = 4326 },
            Accuracy = 10,
            BatteryLevel = 83,
            RecordedAt = recordedAt
        };
}

public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES")))
        {
            Skip = "Set FAMILYNEST_TEST_POSTGRES to a migrated PostgreSQL test database.";
        }
    }
}
