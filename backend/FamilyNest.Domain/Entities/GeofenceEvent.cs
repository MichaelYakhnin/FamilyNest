namespace FamilyNest.Domain.Entities;

public sealed class GeofenceEvent
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public Guid PlaceId { get; set; }
    public Place Place { get; set; } = null!;
    public GeofenceEventType EventType { get; set; }
    public DateTimeOffset OccurredAt { get; set; }
}
