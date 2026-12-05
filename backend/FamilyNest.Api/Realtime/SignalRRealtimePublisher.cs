using FamilyNest.Application.Locations;
using FamilyNest.Application.Realtime;
using Microsoft.AspNetCore.SignalR;

namespace FamilyNest.Api.Realtime;

public sealed class SignalRRealtimePublisher(
    IHubContext<LocationHub> hub,
    IFamilyMembershipReader memberships) : IRealtimePublisher
{
    public async Task LocationUpdatedAsync(
        Guid userId,
        LocationUpdate location,
        CancellationToken cancellationToken)
    {
        var familyIds = await memberships.GetFamilyIdsAsync(userId, cancellationToken);
        var sends = familyIds.Select(familyId =>
            hub.Clients.Group(LocationHub.FamilyGroup(familyId))
                .SendAsync(
                    nameof(ILocationClient.LocationUpdated),
                    new LocationUpdatedEvent(
                        familyId,
                        userId,
                        location.Latitude,
                        location.Longitude,
                        location.Accuracy,
                        location.BatteryLevel,
                        location.RecordedAt.ToUniversalTime()),
                    cancellationToken));

        await Task.WhenAll(sends);
    }

    public Task MemberJoinedAsync(
        Guid familyId,
        Guid userId,
        DateTimeOffset joinedAt,
        CancellationToken cancellationToken) =>
        hub.Clients.Group(LocationHub.FamilyGroup(familyId))
            .SendAsync(
                nameof(ILocationClient.MemberJoined),
                new FamilyMemberEvent(familyId, userId, joinedAt.ToUniversalTime()),
                cancellationToken);

    public async Task SharingPausedAsync(
        Guid userId,
        DateTimeOffset pausedAt,
        CancellationToken cancellationToken)
    {
        var familyIds = await memberships.GetFamilyIdsAsync(userId, cancellationToken);
        var sends = familyIds.Select(familyId =>
            hub.Clients.Group(LocationHub.FamilyGroup(familyId))
                .SendAsync(
                    nameof(ILocationClient.SharingPaused),
                    new FamilyMemberEvent(familyId, userId, pausedAt.ToUniversalTime()),
                    cancellationToken));

        await Task.WhenAll(sends);
    }

    public async Task SOSActivatedAsync(
        Guid userId,
        DateTimeOffset occurredAt,
        CancellationToken cancellationToken)
    {
        var familyIds = await memberships.GetFamilyIdsAsync(userId, cancellationToken);
        var sends = familyIds.Select(familyId =>
            hub.Clients.Group(LocationHub.FamilyGroup(familyId))
                .SendAsync(
                    nameof(ILocationClient.SOSActivated),
                    new FamilyMemberEvent(familyId, userId, occurredAt.ToUniversalTime()),
                    cancellationToken));

        await Task.WhenAll(sends);
    }
}
