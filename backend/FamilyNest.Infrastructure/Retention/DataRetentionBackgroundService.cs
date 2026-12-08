using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FamilyNest.Infrastructure.Retention;

/// <summary>Prunes old data shortly after startup and then once a day.</summary>
public sealed class DataRetentionBackgroundService(
    IServiceScopeFactory serviceScopeFactory,
    ILogger<DataRetentionBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan StartupDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            // Let migrations and the first requests go first.
            await Task.Delay(StartupDelay, stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = serviceScopeFactory.CreateAsyncScope();
                var retention = scope.ServiceProvider.GetRequiredService<DataRetentionService>();
                var result = await retention.PruneAsync(DateTimeOffset.UtcNow, stoppingToken);
                logger.LogInformation(
                    "Data retention removed {LocationSnapshots} locations, {GeofenceEvents} place events, "
                    + "{RefreshTokens} sessions and {FamilyInvitations} invitations",
                    result.LocationSnapshots, result.GeofenceEvents,
                    result.RefreshTokens, result.FamilyInvitations);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // A failed pass (for example a database outage) must not stop the host.
                logger.LogError(exception, "Data retention failed; retrying at the next interval");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
