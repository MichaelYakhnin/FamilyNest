using FamilyNest.Application.Locations;
using FamilyNest.Application.Notifications;
using FamilyNest.Application.Realtime;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using NetTopologySuite.Geometries;

namespace FamilyNest.Infrastructure.Locations;

public sealed class LocationService(
    ApplicationDbContext dbContext,
    ILogger<LocationService> logger,
    IRealtimePublisher realtimePublisher,
    INotificationService notificationService) : ILocationService
{
    public async Task<bool> StoreAsync(
        Guid userId,
        LocationUpdate location,
        CancellationToken cancellationToken)
    {
        var pausedAt = await dbContext.Users
            .Where(user => user.Id == userId)
            .Select(user => user.LocationSharingPausedAt)
            .SingleOrDefaultAsync(cancellationToken);
        if (pausedAt is not null)
        {
            logger.LogDebug("Location update rejected because sharing is paused");
            return false;
        }

        dbContext.LocationSnapshots.Add(new LocationSnapshot
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Location = new Point(location.Longitude, location.Latitude) { SRID = 4326 },
            Accuracy = location.Accuracy,
            BatteryLevel = location.BatteryLevel,
            RecordedAt = location.RecordedAt.ToUniversalTime()
        });

        await notificationService.RecordBatteryLevelAsync(
            userId, location.BatteryLevel, cancellationToken);
        logger.LogDebug("Location update stored");
        await realtimePublisher.LocationUpdatedAsync(userId, location, cancellationToken);
        return true;
    }

    public async Task<LocationSharingResponse> GetSharingAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var pausedAt = await dbContext.Users
            .Where(user => user.Id == userId)
            .Select(user => user.LocationSharingPausedAt)
            .SingleOrDefaultAsync(cancellationToken);
        return new LocationSharingResponse(pausedAt is not null, pausedAt);
    }

    public async Task<LocationSharingResponse> SetSharingPausedAsync(
        Guid userId,
        bool paused,
        CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.SingleAsync(item => item.Id == userId, cancellationToken);
        var wasPaused = user.LocationSharingPausedAt is not null;
        if (paused == wasPaused)
        {
            return new LocationSharingResponse(wasPaused, user.LocationSharingPausedAt);
        }

        user.LocationSharingPausedAt = paused ? DateTimeOffset.UtcNow : null;
        await dbContext.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Location sharing {SharingState}", paused ? "paused" : "resumed");

        if (user.LocationSharingPausedAt is { } pausedAt)
        {
            await realtimePublisher.SharingPausedAsync(userId, pausedAt, cancellationToken);
        }

        return new LocationSharingResponse(paused, user.LocationSharingPausedAt);
    }

    public async Task<IReadOnlyList<LatestLocationResponse>?> GetLatestAsync(
        Guid userId,
        Guid familyId,
        CancellationToken cancellationToken)
    {
        var isMember = await dbContext.FamilyMembers
            .AnyAsync(member => member.FamilyId == familyId && member.UserId == userId, cancellationToken);
        if (!isMember)
        {
            return null;
        }

        var snapshots = await dbContext.FamilyMembers
            .AsNoTracking()
            .Where(member => member.FamilyId == familyId
                && member.User.LocationSharingPausedAt == null
                && dbContext.FamilyMembers.Any(caller =>
                    caller.FamilyId == familyId && caller.UserId == userId))
            .Select(member => member.User.LocationSnapshots
                .OrderByDescending(snapshot => snapshot.RecordedAt)
                .ThenByDescending(snapshot => snapshot.Id)
                .FirstOrDefault())
            .ToListAsync(cancellationToken);

        logger.LogDebug("Latest family locations retrieved");
        return snapshots
            .Where(snapshot => snapshot is not null)
            .Select(snapshot => new LatestLocationResponse(
                snapshot!.UserId,
                snapshot.Location.Y,
                snapshot.Location.X,
                snapshot.Accuracy,
                snapshot.BatteryLevel,
                snapshot.RecordedAt))
            .ToArray();
    }

    public async Task<IReadOnlyList<LocationHistoryResponse>?> GetHistoryAsync(
        Guid callerId,
        Guid familyId,
        Guid userId,
        DateTimeOffset from,
        DateTimeOffset until,
        CancellationToken cancellationToken)
    {
        var callerAndTargetAreMembers = await dbContext.FamilyMembers
            .AnyAsync(caller =>
                caller.FamilyId == familyId && caller.UserId == callerId
                && dbContext.FamilyMembers.Any(target =>
                    target.FamilyId == familyId && target.UserId == userId),
                cancellationToken);
        if (!callerAndTargetAreMembers)
        {
            return null;
        }

        var fromUtc = from.ToUniversalTime();
        var untilUtc = until.ToUniversalTime();
        var snapshots = await dbContext.LocationSnapshots
            .AsNoTracking()
            .Where(snapshot =>
                snapshot.UserId == userId
                && snapshot.RecordedAt >= fromUtc
                && snapshot.RecordedAt < untilUtc
                && dbContext.FamilyMembers.Any(caller =>
                    caller.FamilyId == familyId && caller.UserId == callerId)
                && dbContext.FamilyMembers.Any(target =>
                    target.FamilyId == familyId && target.UserId == userId))
            .OrderBy(snapshot => snapshot.RecordedAt)
            .ThenBy(snapshot => snapshot.Id)
            .ToListAsync(cancellationToken);

        logger.LogDebug("Family member location history retrieved");
        return snapshots.Select(snapshot => new LocationHistoryResponse(
            snapshot.UserId,
            snapshot.Location.Y,
            snapshot.Location.X,
            snapshot.Accuracy,
            snapshot.BatteryLevel,
            snapshot.RecordedAt)).ToArray();
    }
}
