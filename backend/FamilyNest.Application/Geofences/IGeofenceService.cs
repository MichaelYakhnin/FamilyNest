namespace FamilyNest.Application.Geofences;

public interface IGeofenceService
{
    Task ProcessAsync(CancellationToken cancellationToken);
}
