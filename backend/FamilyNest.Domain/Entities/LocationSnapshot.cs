using NetTopologySuite.Geometries;

namespace FamilyNest.Domain.Entities;

public sealed class LocationSnapshot
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Point Location { get; set; } = null!;
    public double Accuracy { get; set; }
    public int BatteryLevel { get; set; }
    public DateTimeOffset RecordedAt { get; set; }
}
