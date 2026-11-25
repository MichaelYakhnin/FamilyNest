using FamilyNest.Domain.Entities;

namespace FamilyNest.Application.Notifications;

public sealed record FamilyNotificationRequest(
    Guid FamilyId,
    Guid ActorUserId,
    NotificationType Type,
    string Title,
    string Body,
    IReadOnlyDictionary<string, string> Data);
