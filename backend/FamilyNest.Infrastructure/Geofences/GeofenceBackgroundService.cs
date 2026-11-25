using FamilyNest.Application.Geofences;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FamilyNest.Infrastructure.Geofences;

public sealed class GeofenceBackgroundService(
    IServiceScopeFactory serviceScopeFactory,
    ILogger<GeofenceBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = serviceScopeFactory.CreateAsyncScope();
                var geofenceService = scope.ServiceProvider.GetRequiredService<IGeofenceService>();
                await geofenceService.ProcessAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // A failed pass (for example a database outage) must not stop the host.
                logger.LogError(exception, "Geofence processing failed; retrying at the next interval");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
