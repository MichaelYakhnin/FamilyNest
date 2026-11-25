namespace FamilyNest.Application.Realtime;

/// <summary>A location reading sent to an authorized family group.</summary>
public sealed record LocationUpdatedEvent(
    Guid FamilyId,
    Guid UserId,
    double Latitude,
    double Longitude,
    double Accuracy,
    int BatteryLevel,
    DateTimeOffset RecordedAt);
