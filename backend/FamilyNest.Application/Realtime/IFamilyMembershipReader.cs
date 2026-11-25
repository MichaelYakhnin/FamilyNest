namespace FamilyNest.Application.Realtime;

public interface IFamilyMembershipReader
{
    Task<bool> IsMemberAsync(Guid userId, Guid familyId, CancellationToken cancellationToken);

    Task<IReadOnlyList<Guid>> GetFamilyIdsAsync(Guid userId, CancellationToken cancellationToken);
}
