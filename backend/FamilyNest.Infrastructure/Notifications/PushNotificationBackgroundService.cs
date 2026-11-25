using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FamilyNest.Infrastructure.Notifications;

public sealed class PushNotificationBackgroundService(
    IServiceScopeFactory serviceScopeFactory,
    ILogger<PushNotificationBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await using var scope = serviceScopeFactory.CreateAsyncScope();
                var dispatcher = scope.ServiceProvider
                    .GetRequiredService<PushNotificationDeliveryService>();
                await dispatcher.DispatchPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                // A failed pass (for example a database outage) must not stop the host.
                logger.LogError(exception, "Push notification dispatch failed; retrying at the next interval");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
