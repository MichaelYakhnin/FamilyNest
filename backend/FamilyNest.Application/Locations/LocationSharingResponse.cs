namespace FamilyNest.Application.Locations;

/// <summary>Whether the authenticated user is sharing their location.</summary>
public sealed record LocationSharingResponse(bool Paused, DateTimeOffset? PausedAt);
