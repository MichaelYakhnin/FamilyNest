using FamilyNest.Application.Places;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace FamilyNest.Infrastructure.Places;

public sealed class PlaceService(ApplicationDbContext dbContext) : IPlaceService
{
    public async Task<IReadOnlyList<PlaceResponse>?> GetForFamilyAsync(
        Guid userId, Guid familyId, CancellationToken cancellationToken)
    {
        if (!await dbContext.FamilyMembers.AnyAsync(
                member => member.UserId == userId && member.FamilyId == familyId, cancellationToken))
        {
            return null;
        }

        var places = await dbContext.Places.AsNoTracking()
            .Where(place => place.FamilyId == familyId
                && place.Family.Members.Any(member => member.UserId == userId))
            .OrderBy(place => place.Name)
            .ThenBy(place => place.Id)
            .ToListAsync(cancellationToken);
        return places.Select(ToResponse).ToArray();
    }

    public async Task<PlaceResponse?> CreateAsync(
        Guid userId, Guid familyId, PlaceDetails details, CancellationToken cancellationToken)
    {
        if (!await dbContext.FamilyMembers.AnyAsync(
                member => member.UserId == userId && member.FamilyId == familyId, cancellationToken))
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        var place = new Place
        {
            Id = Guid.NewGuid(),
            FamilyId = familyId,
            Name = details.Name,
            Location = new Point(details.Longitude, details.Latitude) { SRID = 4326 },
            RadiusMeters = details.RadiusMeters,
            CreatedAt = now,
            UpdatedAt = now
        };
        dbContext.Places.Add(place);
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(place);
    }

    public async Task<PlaceResponse?> UpdateAsync(
        Guid userId, Guid placeId, PlaceDetails details, CancellationToken cancellationToken)
    {
        var place = await dbContext.Places.SingleOrDefaultAsync(
            item => item.Id == placeId && item.Family.Members.Any(member => member.UserId == userId),
            cancellationToken);
        if (place is null)
        {
            return null;
        }

        place.Name = details.Name;
        place.Location = new Point(details.Longitude, details.Latitude) { SRID = 4326 };
        place.RadiusMeters = details.RadiusMeters;
        place.UpdatedAt = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);
        return ToResponse(place);
    }

    public async Task<bool> DeleteAsync(Guid userId, Guid placeId, CancellationToken cancellationToken) =>
        await dbContext.Places
            .Where(place => place.Id == placeId && place.Family.Members.Any(member => member.UserId == userId))
            .ExecuteDeleteAsync(cancellationToken) > 0;

    private static PlaceResponse ToResponse(Place place) =>
        new(place.Id, place.FamilyId, place.Name, place.Location.Y, place.Location.X,
            place.RadiusMeters, place.CreatedAt, place.UpdatedAt);
}
