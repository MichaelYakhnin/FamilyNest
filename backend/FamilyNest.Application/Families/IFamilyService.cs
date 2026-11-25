namespace FamilyNest.Application.Families;

public interface IFamilyService
{
    Task<FamilyResponse> CreateAsync(
        Guid userId,
        string name,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FamilyResponse>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<FamilyInvitationResponse?> CreateInvitationAsync(
        Guid userId,
        Guid familyId,
        CancellationToken cancellationToken);

    Task<FamilyResponse?> JoinAsync(
        Guid userId,
        string token,
        CancellationToken cancellationToken);
}
