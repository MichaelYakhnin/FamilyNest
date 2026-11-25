namespace FamilyNest.Application.Realtime;

/// <summary>A family member event sent to an authorized family group.</summary>
public sealed record FamilyMemberEvent(Guid FamilyId, Guid UserId, DateTimeOffset OccurredAt);
