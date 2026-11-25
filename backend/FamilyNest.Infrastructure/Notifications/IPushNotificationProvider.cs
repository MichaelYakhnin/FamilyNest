using FamilyNest.Domain.Entities;

namespace FamilyNest.Infrastructure.Notifications;

public enum PushDeliveryResult
{
    Delivered,
    InvalidDeviceToken
}

public interface IPushNotificationProvider
{
    DevicePlatform Platform { get; }

    Task<PushDeliveryResult> SendAsync(
        NotificationDevice device,
        PendingPushNotification notification,
        CancellationToken cancellationToken);
}
