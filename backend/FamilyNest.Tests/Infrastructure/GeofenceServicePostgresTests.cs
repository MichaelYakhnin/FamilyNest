using FamilyNest.Domain.Entities;
using FamilyNest.Application.Notifications;
using FamilyNest.Infrastructure.Data;
using FamilyNest.Infrastructure.Geofences;
using FamilyNest.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

namespace FamilyNest.Tests.Infrastructure;

public sealed class GeofenceServicePostgresTests
{
    [PostgresFact]
    public async Task ProcessAsync_RecordsOnlyGeofenceStateTransitions()
    {
        var connectionString = Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES")!;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite())
            .Options;
        await using var db = new ApplicationDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var userId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var placeId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        db.Users.AddRange(
            new User { Id = userId, UserName = userId.ToString() },
            new User { Id = recipientId, UserName = recipientId.ToString() });
        db.Families.Add(new Family { Id = familyId, Name = "Geofence test", CreatedAt = now });
        db.FamilyMembers.AddRange(
            new FamilyMember { FamilyId = familyId, UserId = userId, JoinedAt = now },
            new FamilyMember { FamilyId = familyId, UserId = recipientId, JoinedAt = now });
        db.Places.Add(new Place
        {
            Id = placeId,
            FamilyId = familyId,
            Name = "Test place",
            Location = new Point(0, 0) { SRID = 4326 },
            RadiusMeters = 100,
            CreatedAt = now,
            UpdatedAt = now
        });
        db.LocationSnapshots.Add(NewSnapshot(userId, 0.0005, now));
        await db.SaveChangesAsync();

        var notificationService = new NotificationService(
            db,
            Options.Create(new PushNotificationOptions { Enabled = true }));
        await notificationService.RegisterDeviceAsync(
            recipientId, "Android", "family-member-token", CancellationToken.None);
        var service = new GeofenceService(
            db, NullLogger<GeofenceService>.Instance, notificationService);
        await service.ProcessAsync(CancellationToken.None);
        await service.ProcessAsync(CancellationToken.None);

        var entered = Assert.Single(await db.GeofenceEvents.AsNoTracking().ToListAsync());
        Assert.Equal(GeofenceEventType.Entered, entered.EventType);
        var entryNotification = Assert.Single(
            await db.PendingPushNotifications.AsNoTracking().ToListAsync());
        Assert.Equal(NotificationType.EnteredPlace, entryNotification.Type);
        Assert.Equal(recipientId, entryNotification.RecipientUserId);

        db.LocationSnapshots.Add(NewSnapshot(userId, 0.002, now.AddMinutes(1)));
        await db.SaveChangesAsync();
        await service.ProcessAsync(CancellationToken.None);
        await service.ProcessAsync(CancellationToken.None);

        var events = await db.GeofenceEvents.AsNoTracking().ToListAsync();
        Assert.Equal(2, events.Count);
        Assert.Contains(events, item => item.EventType == GeofenceEventType.Entered);
        Assert.Contains(events, item => item.EventType == GeofenceEventType.Exited);
        var notifications = await db.PendingPushNotifications.AsNoTracking().ToListAsync();
        Assert.Equal(2, notifications.Count);
        Assert.Contains(notifications, item => item.Type == NotificationType.EnteredPlace);
        Assert.Contains(notifications, item => item.Type == NotificationType.ExitedPlace);
    }

    private static LocationSnapshot NewSnapshot(Guid userId, double longitude, DateTimeOffset recordedAt) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Location = new Point(longitude, 0) { SRID = 4326 },
            Accuracy = 5,
            BatteryLevel = 80,
            RecordedAt = recordedAt
        };
}
