namespace FamilyNest.Domain.Entities;

public sealed class PendingPushNotification
{
    public Guid Id { get; set; }
    public Guid DeviceId { get; set; }
    public NotificationDevice Device { get; set; } = null!;
    public Guid RecipientUserId { get; set; }
    public NotificationType Type { get; set; }
    public required string Title { get; set; }
    public required string Body { get; set; }
    public required string DataJson { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public int AttemptCount { get; set; }
}
