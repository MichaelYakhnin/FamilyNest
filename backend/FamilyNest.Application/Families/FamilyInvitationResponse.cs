namespace FamilyNest.Application.Families;

/// <summary>Contains a family invitation token and its expiration time.</summary>
public sealed record FamilyInvitationResponse(
    Guid FamilyId,
    string Token,
    DateTimeOffset ExpiresAt);
