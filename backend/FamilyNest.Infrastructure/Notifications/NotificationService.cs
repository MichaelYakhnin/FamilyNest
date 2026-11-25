using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FamilyNest.Application.Notifications;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FamilyNest.Infrastructure.Notifications;

public sealed class NotificationService(
    ApplicationDbContext dbContext,
    IOptions<PushNotificationOptions> options) : INotificationService
{
    private readonly PushNotificationOptions _options = options.Value;

    public async Task<DeviceRegistrationResponse> RegisterDeviceAsync(
        Guid userId,
        string platform,
        string token,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<DevicePlatform>(platform, ignoreCase: true, out var devicePlatform)
            || !Enum.IsDefined(devicePlatform))
        {
            throw new ArgumentException("The device platform must be Android or iOS.", nameof(platform));
        }

        var normalizedToken = token.Trim();
        var tokenHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(normalizedToken)));
        var now = DateTimeOffset.UtcNow;
        var device = await dbContext.NotificationDevices.SingleOrDefaultAsync(
            item => item.Platform == devicePlatform && item.TokenHash == tokenHash,
            cancellationToken);

        if (device is null)
        {
            device = new NotificationDevice
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Platform = devicePlatform,
                Token = normalizedToken,
                TokenHash = tokenHash,
                CreatedAt = now,
                UpdatedAt = now
            };
            dbContext.NotificationDevices.Add(device);
        }
        else
        {
            if (device.UserId != userId)
            {
                await dbContext.PendingPushNotifications
                    .Where(notification => notification.DeviceId == device.Id)
                    .ExecuteDeleteAsync(cancellationToken);
                device.UserId = userId;
            }

            device.Token = normalizedToken;
            device.UpdatedAt = now;
        }

        await dbContext.SaveChangesAsync(cancellationToken);
        var platformName = device.Platform == DevicePlatform.Ios ? "iOS" : "Android";
        return new DeviceRegistrationResponse(device.Id, platformName, device.UpdatedAt);
    }

    public async Task<bool> RemoveDeviceAsync(
        Guid userId,
        Guid deviceId,
        CancellationToken cancellationToken) =>
        await dbContext.NotificationDevices
            .Where(device => device.Id == deviceId && device.UserId == userId)
            .ExecuteDeleteAsync(cancellationToken) > 0;

    public async Task RecordBatteryLevelAsync(
        Guid userId,
        int batteryLevel,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
            return;
        }

        var transaction = dbContext.Database.CurrentTransaction is null
            ? await dbContext.Database.BeginTransactionAsync(cancellationToken)
            : null;
        try
        {
            var shouldAlert = batteryLevel <= _options.LowBatteryThresholdPercent;
            var state = await dbContext.UserBatteryAlertStates.SingleOrDefaultAsync(
                item => item.UserId == userId,
                cancellationToken);

            if (state is null)
            {
                if (shouldAlert)
                {
                    state = new UserBatteryAlertState
                    {
                        UserId = userId,
                        IsLow = true,
                        UpdatedAt = DateTimeOffset.UtcNow
                    };
                    dbContext.UserBatteryAlertStates.Add(state);
                    await QueueForUserFamiliesAsync(
                        userId,
                        NotificationType.LowBattery,
                        "Low battery",
                        $"A family member's battery is at {batteryLevel}%.",
                        new Dictionary<string, string>
                        {
                            ["userId"] = userId.ToString(),
                            ["batteryLevel"] = batteryLevel.ToString()
                        },
                        cancellationToken);
                }
            }
            else if (state.IsLow != shouldAlert)
            {
                state.IsLow = shouldAlert;
                state.UpdatedAt = DateTimeOffset.UtcNow;

                if (shouldAlert)
                {
                    await QueueForUserFamiliesAsync(
                        userId,
                        NotificationType.LowBattery,
                        "Low battery",
                        $"A family member's battery is at {batteryLevel}%.",
                        new Dictionary<string, string>
                        {
                            ["userId"] = userId.ToString(),
                            ["batteryLevel"] = batteryLevel.ToString()
                        },
                        cancellationToken);
                }
            }

            await dbContext.SaveChangesAsync(cancellationToken);
            if (transaction is not null)
            {
                await transaction.CommitAsync(cancellationToken);
            }
        }
        finally
        {
            if (transaction is not null)
            {
                await transaction.DisposeAsync();
            }
        }
    }

    public async Task QueueFamilyNotificationsAsync(
        IReadOnlyCollection<FamilyNotificationRequest> notifications,
        CancellationToken cancellationToken)
    {
        if (_options.Enabled && notifications.Count != 0)
        {
            await QueueFamilyNotificationsCoreAsync(notifications, cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task QueueSosAsync(Guid userId, CancellationToken cancellationToken)
    {
        if (_options.Enabled)
        {
            await QueueForUserFamiliesAsync(
                userId,
                NotificationType.SOS,
                "SOS alert",
                "A family member needs help.",
                new Dictionary<string, string> { ["userId"] = userId.ToString() },
                cancellationToken);
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private async Task QueueForUserFamiliesAsync(
        Guid userId,
        NotificationType type,
        string title,
        string body,
        IReadOnlyDictionary<string, string> data,
        CancellationToken cancellationToken)
    {
        var familyIds = await dbContext.FamilyMembers
            .Where(member => member.UserId == userId)
            .Select(member => member.FamilyId)
            .ToArrayAsync(cancellationToken);
        var notifications = familyIds
            .Select(familyId => new FamilyNotificationRequest(
                familyId, userId, type, title, body, data))
            .ToArray();

        await QueueFamilyNotificationsCoreAsync(notifications, cancellationToken);
    }

    private async Task QueueFamilyNotificationsCoreAsync(
        IReadOnlyCollection<FamilyNotificationRequest> notifications,
        CancellationToken cancellationToken)
    {
        if (notifications.Count == 0)
        {
            return;
        }

        var familyIds = notifications.Select(item => item.FamilyId).Distinct().ToArray();
        var memberships = await dbContext.FamilyMembers
            .AsNoTracking()
            .Where(member => familyIds.Contains(member.FamilyId))
            .Select(member => new { member.FamilyId, member.UserId })
            .ToListAsync(cancellationToken);
        var recipientIds = notifications
            .SelectMany(notification => memberships
                .Where(member => member.FamilyId == notification.FamilyId
                    && member.UserId != notification.ActorUserId)
                .Select(member => member.UserId))
            .Distinct()
            .ToArray();
        var devices = await dbContext.NotificationDevices
            .Where(device => recipientIds.Contains(device.UserId))
            .ToListAsync(cancellationToken);
        var devicesByUser = devices.GroupBy(device => device.UserId)
            .ToDictionary(group => group.Key, group => group.ToArray());
        var now = DateTimeOffset.UtcNow;
        var pending = new List<PendingPushNotification>();

        foreach (var notification in notifications)
        {
            foreach (var member in memberships.Where(member =>
                         member.FamilyId == notification.FamilyId
                         && member.UserId != notification.ActorUserId))
            {
                if (!devicesByUser.TryGetValue(member.UserId, out var recipientDevices))
                {
                    continue;
                }

                var data = notification.Data.ToDictionary(item => item.Key, item => item.Value);
                data["type"] = notification.Type.ToString();
                data["familyId"] = notification.FamilyId.ToString();

                foreach (var device in recipientDevices)
                {
                    pending.Add(new PendingPushNotification
                    {
                        Id = Guid.NewGuid(),
                        DeviceId = device.Id,
                        RecipientUserId = member.UserId,
                        Type = notification.Type,
                        Title = notification.Title,
                        Body = notification.Body,
                        DataJson = JsonSerializer.Serialize(data),
                        CreatedAt = now,
                        NextAttemptAt = now
                    });
                }
            }
        }

        if (pending.Count != 0)
        {
            dbContext.PendingPushNotifications.AddRange(pending);
        }
    }
}
