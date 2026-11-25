namespace FamilyNest.Application.Locations;

public interface ILocationService
{
    Task StoreAsync(Guid userId, LocationUpdate location, CancellationToken cancellationToken);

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
