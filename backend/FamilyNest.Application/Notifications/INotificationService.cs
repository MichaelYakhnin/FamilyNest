namespace FamilyNest.Application.Notifications;

public interface INotificationService
{
    Task<DeviceRegistrationResponse> RegisterDeviceAsync(
        Guid userId,
        string platform,
        string token,
        CancellationToken cancellationToken);

    Task<bool> RemoveDeviceAsync(
        Guid userId,
        Guid deviceId,
        CancellationToken cancellationToken);

    Task RecordBatteryLevelAsync(
        Guid userId,
        int batteryLevel,
        CancellationToken cancellationToken);

    Task QueueFamilyNotificationsAsync(
        IReadOnlyCollection<FamilyNotificationRequest> notifications,
        CancellationToken cancellationToken);

    Task QueueSosAsync(Guid userId, CancellationToken cancellationToken);
}
