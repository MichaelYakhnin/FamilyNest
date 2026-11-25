using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FamilyNest.Infrastructure.Notifications;

public sealed class PushNotificationDeliveryService(
    ApplicationDbContext dbContext,
    IEnumerable<IPushNotificationProvider> providers,
    IOptions<PushNotificationOptions> options,
    ILogger<PushNotificationDeliveryService> logger)
{
    private readonly IReadOnlyDictionary<DevicePlatform, IPushNotificationProvider> _providers =
        providers.ToDictionary(provider => provider.Platform);
    private readonly PushNotificationOptions _options = options.Value;
    private const int BatchSize = 50;

    public async Task DispatchPendingAsync(CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var pending = await dbContext.PendingPushNotifications
            .Include(notification => notification.Device)
            .Where(notification => notification.NextAttemptAt <= now)
            .OrderBy(notification => notification.NextAttemptAt)
            .ThenBy(notification => notification.CreatedAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);
        var invalidDevices = new HashSet<Guid>();

        foreach (var notification in pending)
        {
            var device = notification.Device;
            if (invalidDevices.Contains(device.Id)
                || device.UserId != notification.RecipientUserId)
            {
                dbContext.PendingPushNotifications.Remove(notification);
                continue;
            }

            try
            {
                var result = await _providers[device.Platform]
                    .SendAsync(device, notification, cancellationToken);
                if (result == PushDeliveryResult.InvalidDeviceToken)
                {
                    invalidDevices.Add(device.Id);
                    dbContext.NotificationDevices.Remove(device);
                    logger.LogInformation("Removed an invalid push device registration");
                }
                else
                {
                    dbContext.PendingPushNotifications.Remove(notification);
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                notification.AttemptCount++;
                var retrySeconds = Math.Min(3600, Math.Pow(2, Math.Min(notification.AttemptCount, 12)));
                notification.NextAttemptAt = now.AddSeconds(retrySeconds);
                logger.LogError(
                    "Push delivery {NotificationId} failed with {FailureType} and HTTP status {StatusCode}; retry scheduled",
                    notification.Id,
                    exception.GetType().Name,
                    (exception as HttpRequestException)?.StatusCode);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);
    }
}
