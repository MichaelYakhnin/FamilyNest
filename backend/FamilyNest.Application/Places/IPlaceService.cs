namespace FamilyNest.Application.Places;

public interface IPlaceService
{
    Task<IReadOnlyList<PlaceResponse>?> GetForFamilyAsync(
        Guid userId, Guid familyId, CancellationToken cancellationToken);

    Task<PlaceResponse?> CreateAsync(
        Guid userId, Guid familyId, PlaceDetails details, CancellationToken cancellationToken);

    Task<PlaceResponse?> UpdateAsync(
        Guid userId, Guid placeId, PlaceDetails details, CancellationToken cancellationToken);

    Task<bool> DeleteAsync(Guid userId, Guid placeId, CancellationToken cancellationToken);
}

public sealed record PlaceDetails(string Name, double Latitude, double Longitude, double RadiusMeters);

/// <summary>A family place and its geofence radius in meters.</summary>
public sealed record PlaceResponse(
    Guid Id,
    Guid FamilyId,
    string Name,
    double Latitude,
    double Longitude,
    double RadiusMeters,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);
