namespace FamilyNest.Application.Locations;

public interface ILocationService
{
    /// <summary>Stores a location; returns false without storing when sharing is paused.</summary>
    Task<bool> StoreAsync(Guid userId, LocationUpdate location, CancellationToken cancellationToken);

    Task<LocationSharingResponse> GetSharingAsync(Guid userId, CancellationToken cancellationToken);

    Task<LocationSharingResponse> SetSharingPausedAsync(
        Guid userId,
        bool paused,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<LatestLocationResponse>?> GetLatestAsync(
        Guid userId,
        Guid familyId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<LocationHistoryResponse>?> GetHistoryAsync(
        Guid callerId,
        Guid familyId,
        Guid userId,
        DateTimeOffset from,
        DateTimeOffset until,
        CancellationToken cancellationToken);
}
