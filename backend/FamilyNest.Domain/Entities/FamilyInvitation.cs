namespace FamilyNest.Domain.Entities;

public sealed class FamilyInvitation
{
    public Guid Id { get; set; }
    public required string Token { get; set; }
    public Guid FamilyId { get; set; }
    public Family Family { get; set; } = null!;
    public DateTimeOffset ExpiresAt { get; set; }
}
