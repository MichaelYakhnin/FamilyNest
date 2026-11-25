using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using FamilyNest.Infrastructure.Notifications;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FamilyNest.Tests.Infrastructure;

public sealed class NotificationServicePostgresTests
{
    [PostgresFact]
    public async Task BatteryAlertsRearmAfterRecoveryAndSosQueuesOnlyForFamilyDevices()
    {
        var connectionString = Environment.GetEnvironmentVariable("FAMILYNEST_TEST_POSTGRES")!;
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString, postgres => postgres.UseNetTopologySuite())
            .Options;
        await using var db = new ApplicationDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync();

        var actorId = Guid.NewGuid();
        var recipientId = Guid.NewGuid();
        var outsiderId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;
        db.Users.AddRange(NewUser(actorId), NewUser(recipientId), NewUser(outsiderId));
        db.Families.Add(new Family { Id = familyId, Name = "Notifications", CreatedAt = now });
        db.FamilyMembers.AddRange(
            NewMember(familyId, actorId, now),
            NewMember(familyId, recipientId, now));
        await db.SaveChangesAsync();

        var service = new NotificationService(
            db,
            Options.Create(new PushNotificationOptions
            {
                Enabled = true,
                LowBatteryThresholdPercent = 10
            }));
        await service.RegisterDeviceAsync(actorId, "Android", "actor-token", CancellationToken.None);
        var android = await service.RegisterDeviceAsync(
            recipientId, "Android", "recipient-token", CancellationToken.None);
        var ios = await service.RegisterDeviceAsync(
            recipientId, "iOS", "ios-token", CancellationToken.None);
        var repeated = await service.RegisterDeviceAsync(
            recipientId, "Android", "recipient-token", CancellationToken.None);

        Assert.Equal(android.Id, repeated.Id);
        Assert.Equal(3, await db.NotificationDevices.CountAsync());

        await service.RecordBatteryLevelAsync(actorId, 10, CancellationToken.None);
        await service.RecordBatteryLevelAsync(actorId, 5, CancellationToken.None);
        Assert.Equal(2, await db.PendingPushNotifications.CountAsync(
            notification => notification.Type == NotificationType.LowBattery));

        await service.RecordBatteryLevelAsync(actorId, 11, CancellationToken.None);
        await service.RecordBatteryLevelAsync(actorId, 10, CancellationToken.None);
        await service.QueueSosAsync(actorId, CancellationToken.None);

        Assert.Equal(4, await db.PendingPushNotifications.CountAsync(
            notification => notification.Type == NotificationType.LowBattery));
        Assert.Equal(2, await db.PendingPushNotifications.CountAsync(
            notification => notification.Type == NotificationType.SOS));
        Assert.False(await db.PendingPushNotifications.AnyAsync(
            notification => notification.RecipientUserId == actorId
                || notification.RecipientUserId == outsiderId));
        Assert.Equal("iOS", ios.Platform);
    }

    private static User NewUser(Guid id) =>
        new() { Id = id, UserName = id.ToString() };

    private static FamilyMember NewMember(Guid familyId, Guid userId, DateTimeOffset joinedAt) =>
        new() { FamilyId = familyId, UserId = userId, JoinedAt = joinedAt };
}
