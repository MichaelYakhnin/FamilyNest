using FamilyNest.Application.Locations;

namespace FamilyNest.Application.Realtime;

public interface IRealtimePublisher
{
    Task LocationUpdatedAsync(Guid userId, LocationUpdate location, CancellationToken cancellationToken);

    Task MemberJoinedAsync(Guid familyId, Guid userId, DateTimeOffset joinedAt, CancellationToken cancellationToken);

    Task SharingPausedAsync(Guid userId, DateTimeOffset pausedAt, CancellationToken cancellationToken);

    Task SOSActivatedAsync(Guid userId, DateTimeOffset occurredAt, CancellationToken cancellationToken);
}
