namespace FamilyNest.Application.Locations;

public sealed record LocationUpdate(
    double Latitude,
    double Longitude,
    double Accuracy,
    int BatteryLevel,
    DateTimeOffset RecordedAt);
