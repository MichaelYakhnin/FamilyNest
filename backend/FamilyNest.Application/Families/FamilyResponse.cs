namespace FamilyNest.Application.Families;

/// <summary>Represents a family and its current members.</summary>
public sealed record FamilyResponse(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt,
    IReadOnlyList<FamilyMemberResponse> Members);
