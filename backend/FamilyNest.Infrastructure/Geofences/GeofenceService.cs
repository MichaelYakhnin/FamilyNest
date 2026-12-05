using FamilyNest.Application.Geofences;
using FamilyNest.Application.Notifications;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyNest.Infrastructure.Geofences;

public sealed class GeofenceService(
    ApplicationDbContext dbContext,
    ILogger<GeofenceService> logger,
    INotificationService notificationService) : IGeofenceService
{
    public async Task ProcessAsync(CancellationToken cancellationToken)
    {
        // Paused users are skipped so place changes cannot reveal where they are.
        var latestLocations = await dbContext.FamilyMembers
            .AsNoTracking()
            .Where(member => member.User.LocationSharingPausedAt == null)
            .Select(member => member.User.LocationSnapshots
                .OrderByDescending(snapshot => snapshot.RecordedAt)
                .ThenByDescending(snapshot => snapshot.Id)
                .Select(snapshot => new LatestLocation(snapshot.Id, snapshot.UserId))
                .FirstOrDefault())
            .Where(location => location != null)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (latestLocations.Count == 0)
        {
            return;
        }

        var latestLocationIds = latestLocations.Select(location => location!.Id).ToArray();
        var currentStates = await (
            from member in dbContext.FamilyMembers.AsNoTracking()
            join snapshot in dbContext.LocationSnapshots.AsNoTracking()
                on member.UserId equals snapshot.UserId
            where latestLocationIds.Contains(snapshot.Id)
            join place in dbContext.Places.AsNoTracking()
                on member.FamilyId equals place.FamilyId
            select new GeofenceState(member.UserId, place.Id, member.FamilyId, place.Name,
                EF.Functions.IsWithinDistance(
                    snapshot.Location, place.Location, place.RadiusMeters, true))
        ).ToListAsync(cancellationToken);

        if (currentStates.Count == 0)
        {
            return;
        }

        var activeStates = await dbContext.GeofenceEvents
            .AsNoTracking()
            .Where(current => current.EventType == GeofenceEventType.Entered
                && dbContext.FamilyMembers.Any(member =>
                    member.FamilyId == current.Place.FamilyId
                    && member.UserId == current.UserId)
                && !dbContext.GeofenceEvents.Any(later =>
                    later.UserId == current.UserId
                    && later.PlaceId == current.PlaceId
                    && (later.OccurredAt > current.OccurredAt
                        || (later.OccurredAt == current.OccurredAt
                            && later.Id.CompareTo(current.Id) > 0))))
            .Select(current => new GeofencePair(current.UserId, current.PlaceId))
            .ToListAsync(cancellationToken);
        var previouslyInside = activeStates.ToHashSet();
        var occurredAt = DateTimeOffset.UtcNow;
        var transitions = currentStates
            .Where(state => state.IsInside != previouslyInside.Contains(state.Pair))
            .Select(state => new GeofenceEvent
            {
                Id = Guid.NewGuid(),
                UserId = state.UserId,
                PlaceId = state.PlaceId,
                EventType = state.IsInside
                    ? GeofenceEventType.Entered
                    : GeofenceEventType.Exited,
                OccurredAt = occurredAt
            })
            .ToArray();

        if (transitions.Length == 0)
        {
            return;
        }

        var stateByPair = currentStates.ToDictionary(state => state.Pair);
        var notifications = transitions.Select(transition =>
        {
            var state = stateByPair[new GeofencePair(transition.UserId, transition.PlaceId)];
            var isEntry = transition.EventType == GeofenceEventType.Entered;
            return new FamilyNotificationRequest(
                state.FamilyId,
                state.UserId,
                isEntry ? NotificationType.EnteredPlace : NotificationType.ExitedPlace,
                isEntry ? "Place arrival" : "Place departure",
                isEntry
                    ? $"A family member arrived at {state.PlaceName}."
                    : $"A family member left {state.PlaceName}.",
                new Dictionary<string, string>
                {
                    ["userId"] = state.UserId.ToString(),
                    ["familyId"] = state.FamilyId.ToString(),
                    ["placeId"] = state.PlaceId.ToString(),
                    ["placeName"] = state.PlaceName
                });
        }).ToArray();

        dbContext.GeofenceEvents.AddRange(transitions);
        await notificationService.QueueFamilyNotificationsAsync(notifications, cancellationToken);
        logger.LogInformation("Recorded {GeofenceEventCount} geofence transitions", transitions.Length);
    }

    private sealed record LatestLocation(Guid Id, Guid UserId);
    private readonly record struct GeofencePair(Guid UserId, Guid PlaceId);
    private sealed record GeofenceState(
        Guid UserId,
        Guid PlaceId,
        Guid FamilyId,
        string PlaceName,
        bool IsInside)
    {
        public GeofencePair Pair => new(UserId, PlaceId);
    }
}
