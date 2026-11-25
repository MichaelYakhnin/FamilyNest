namespace FamilyNest.Application.Locations;

/// <summary>The latest recorded location for a family member.</summary>
public sealed record LatestLocationResponse(
    Guid UserId,
    double Latitude,
    double Longitude,
    double Accuracy,
    int BatteryLevel,
    DateTimeOffset RecordedAt);
