using FamilyNest.Application.Realtime;
using FamilyNest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FamilyNest.Infrastructure.Families;

public sealed class FamilyMembershipReader(ApplicationDbContext dbContext) : IFamilyMembershipReader
{
    public Task<bool> IsMemberAsync(Guid userId, Guid familyId, CancellationToken cancellationToken) =>
        dbContext.FamilyMembers.AnyAsync(
            member => member.UserId == userId && member.FamilyId == familyId,
            cancellationToken);

    public async Task<IReadOnlyList<Guid>> GetFamilyIdsAsync(Guid userId, CancellationToken cancellationToken) =>
        await dbContext.FamilyMembers
            .Where(member => member.UserId == userId)
            .Select(member => member.FamilyId)
            .ToListAsync(cancellationToken);
}
