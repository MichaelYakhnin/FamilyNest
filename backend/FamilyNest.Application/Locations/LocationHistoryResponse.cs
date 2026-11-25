namespace FamilyNest.Application.Locations;

/// <summary>A recorded location in a family member's history.</summary>
public sealed record LocationHistoryResponse(
    Guid UserId,
    double Latitude,
    double Longitude,
    double Accuracy,
    int BatteryLevel,
    DateTimeOffset RecordedAt);
