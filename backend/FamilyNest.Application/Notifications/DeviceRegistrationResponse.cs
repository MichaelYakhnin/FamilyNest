namespace FamilyNest.Application.Notifications;

public sealed record DeviceRegistrationResponse(
    Guid Id,
    string Platform,
    DateTimeOffset RegisteredAt);
