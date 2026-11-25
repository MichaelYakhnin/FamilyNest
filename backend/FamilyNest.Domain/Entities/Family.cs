namespace FamilyNest.Domain.Entities;

public sealed class Family
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public ICollection<FamilyMember> Members { get; set; } = [];
    public ICollection<Place> Places { get; set; } = [];
    public ICollection<FamilyInvitation> Invitations { get; set; } = [];
}
