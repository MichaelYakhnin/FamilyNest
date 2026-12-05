namespace FamilyNest.Application.Families;

/// <summary>Represents a user who belongs to a family.</summary>
public sealed record FamilyMemberResponse(
    Guid UserId,
    string? Email,
    DateTimeOffset JoinedAt,
    bool IsSharingPaused);
