using FamilyNest.Application.Locations;
using FamilyNest.Application.Realtime;

namespace FamilyNest.Tests.Infrastructure;

internal sealed class RecordingRealtimePublisher : IRealtimePublisher
{
    public List<(Guid UserId, LocationUpdate Location)> Locations { get; } = [];
    public List<(Guid FamilyId, Guid UserId, DateTimeOffset JoinedAt)> Members { get; } = [];
    public List<(Guid UserId, DateTimeOffset OccurredAt)> SosAlerts { get; } = [];
    public List<(Guid UserId, DateTimeOffset PausedAt)> SharingPauses { get; } = [];

    public Task SharingPausedAsync(Guid userId, DateTimeOffset pausedAt, CancellationToken cancellationToken)
    {
        SharingPauses.Add((userId, pausedAt));
        return Task.CompletedTask;
    }

    public Task LocationUpdatedAsync(Guid userId, LocationUpdate location, CancellationToken cancellationToken)
    {
        Locations.Add((userId, location));
        return Task.CompletedTask;
    }

    public Task MemberJoinedAsync(Guid familyId, Guid userId, DateTimeOffset joinedAt, CancellationToken cancellationToken)
    {
        Members.Add((familyId, userId, joinedAt));
        return Task.CompletedTask;
    }

    public Task SOSActivatedAsync(Guid userId, DateTimeOffset occurredAt, CancellationToken cancellationToken)
    {
        SosAlerts.Add((userId, occurredAt));
        return Task.CompletedTask;
    }
}
