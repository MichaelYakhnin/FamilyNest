using NetTopologySuite.Geometries;

namespace FamilyNest.Domain.Entities;

public sealed class Place
{
    public Guid Id { get; set; }
    public Guid FamilyId { get; set; }
    public Family Family { get; set; } = null!;
    public required string Name { get; set; }
    public Point Location { get; set; } = null!;
    public double RadiusMeters { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
    public ICollection<GeofenceEvent> GeofenceEvents { get; set; } = [];
}
