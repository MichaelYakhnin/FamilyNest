using FamilyNest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace FamilyNest.Infrastructure.Retention;

public sealed record DataRetentionResult(
    int LocationSnapshots,
    int GeofenceEvents,
    int RefreshTokens,
    int FamilyInvitations);

/// <summary>
/// Deletes data the app no longer needs. Location history and place events
/// older than <see cref="DataRetentionOptions.LocationHistoryDays"/> go, except
/// each member's newest location (their "last seen" on the map) and newest
/// event per place (whether they are inside it; without it the next geofence
/// pass would report a false arrival). Expired or revoked sessions and expired
/// invitations go a week after they stopped working.
/// </summary>
public sealed class DataRetentionService(
    ApplicationDbContext dbContext,
    IOptions<DataRetentionOptions> options)
{
    internal static readonly TimeSpan ExpiredRecordGrace = TimeSpan.FromDays(7);

    public async Task<DataRetentionResult> PruneAsync(
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var historyCutoff = now.AddDays(-options.Value.LocationHistoryDays);
        var expiredCutoff = now - ExpiredRecordGrace;

        // Same ordering as the latest-location queries: time, then id.
        var locationSnapshots = await dbContext.LocationSnapshots
            .Where(snapshot => snapshot.RecordedAt < historyCutoff
                && dbContext.LocationSnapshots.Any(newer =>
                    newer.UserId == snapshot.UserId
                    && (newer.RecordedAt > snapshot.RecordedAt
                        || (newer.RecordedAt == snapshot.RecordedAt
                            && newer.Id.CompareTo(snapshot.Id) > 0))))
            .ExecuteDeleteAsync(cancellationToken);

        var geofenceEvents = await dbContext.GeofenceEvents
            .Where(current => current.OccurredAt < historyCutoff
                && dbContext.GeofenceEvents.Any(later =>
                    later.UserId == current.UserId
                    && later.PlaceId == current.PlaceId
                    && (later.OccurredAt > current.OccurredAt
                        || (later.OccurredAt == current.OccurredAt
                            && later.Id.CompareTo(current.Id) > 0))))
            .ExecuteDeleteAsync(cancellationToken);

        var refreshTokens = await dbContext.RefreshTokens
            .Where(token => token.ExpiresAt < expiredCutoff
                || (token.RevokedAt != null && token.RevokedAt < expiredCutoff))
            .ExecuteDeleteAsync(cancellationToken);

        var familyInvitations = await dbContext.FamilyInvitations
            .Where(invitation => invitation.ExpiresAt < expiredCutoff)
            .ExecuteDeleteAsync(cancellationToken);

        return new DataRetentionResult(
            locationSnapshots, geofenceEvents, refreshTokens, familyInvitations);
    }
}
