namespace FamilyNest.Domain.Entities;

public sealed class FamilyMember
{
    public Guid FamilyId { get; set; }
    public Family Family { get; set; } = null!;
    public Guid UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTimeOffset JoinedAt { get; set; }
}
