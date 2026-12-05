using System.Security.Cryptography;
using System.Text;
using FamilyNest.Application.Families;
using FamilyNest.Application.Realtime;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace FamilyNest.Infrastructure.Families;

public sealed class FamilyService(
    ApplicationDbContext dbContext,
    IRealtimePublisher realtimePublisher) : IFamilyService
{
    private static readonly TimeSpan InvitationLifetime = TimeSpan.FromHours(72);

    public async Task<FamilyResponse> CreateAsync(
        Guid userId,
        string name,
        CancellationToken cancellationToken)
    {
        var now = DateTimeOffset.UtcNow;
        var family = new Family
        {
            Id = Guid.NewGuid(),
            Name = name,
            CreatedAt = now,
            Members =
            [
                new FamilyMember
                {
                    UserId = userId,
                    JoinedAt = now
                }
            ]
        };

        dbContext.Families.Add(family);
        await dbContext.SaveChangesAsync(cancellationToken);

        var createdFamily = await dbContext.Families
            .AsNoTracking()
            .Include(item => item.Members)
                .ThenInclude(member => member.User)
            .SingleAsync(item => item.Id == family.Id, cancellationToken);

        return ToResponse(createdFamily);
    }

    public async Task<IReadOnlyList<FamilyResponse>> GetForUserAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var families = await dbContext.Families
            .AsNoTracking()
            .Where(family => family.Members.Any(member => member.UserId == userId))
            .Include(family => family.Members)
                .ThenInclude(member => member.User)
            .OrderBy(family => family.Name)
            .ToListAsync(cancellationToken);

        return families.Select(ToResponse).ToArray();
    }

    public async Task<FamilyInvitationResponse?> CreateInvitationAsync(
        Guid userId,
        Guid familyId,
        CancellationToken cancellationToken)
    {
        var isMember = await dbContext.FamilyMembers
            .AnyAsync(
                member => member.FamilyId == familyId && member.UserId == userId,
                cancellationToken);
        if (!isMember)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        var token = CreateToken();
        var invitation = new FamilyInvitation
        {
            Id = Guid.NewGuid(),
            Token = HashToken(token),
            FamilyId = familyId,
            ExpiresAt = now.Add(InvitationLifetime)
        };

        dbContext.FamilyInvitations.Add(invitation);
        await dbContext.SaveChangesAsync(cancellationToken);

        return new FamilyInvitationResponse(familyId, token, invitation.ExpiresAt);
    }

    public async Task<FamilyResponse?> JoinAsync(
        Guid userId,
        string token,
        CancellationToken cancellationToken)
    {
        var tokenHash = HashToken(token);
        var invitation = await dbContext.FamilyInvitations
            .AsNoTracking()
            .SingleOrDefaultAsync(
                item => item.Token == tokenHash && item.ExpiresAt > DateTimeOffset.UtcNow,
                cancellationToken);
        if (invitation is null)
        {
            return null;
        }

        var alreadyMember = await dbContext.FamilyMembers
            .AnyAsync(
                member => member.FamilyId == invitation.FamilyId && member.UserId == userId,
                cancellationToken);
        if (!alreadyMember)
        {
            dbContext.FamilyMembers.Add(new FamilyMember
            {
                FamilyId = invitation.FamilyId,
                UserId = userId,
                JoinedAt = DateTimeOffset.UtcNow
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var family = await dbContext.Families
            .AsNoTracking()
            .Include(item => item.Members)
                .ThenInclude(member => member.User)
            .SingleAsync(item => item.Id == invitation.FamilyId, cancellationToken);

        var response = ToResponse(family);
        if (!alreadyMember)
        {
            var member = response.Members.Single(item => item.UserId == userId);
            await realtimePublisher.MemberJoinedAsync(
                family.Id, userId, member.JoinedAt, cancellationToken);
        }

        return response;
    }

    private static FamilyResponse ToResponse(Family family) =>
        new(
            family.Id,
            family.Name,
            family.CreatedAt,
            family.Members
                .OrderBy(member => member.JoinedAt)
                .Select(member => new FamilyMemberResponse(
                    member.UserId,
                    member.User.Email,
                    member.JoinedAt,
                    member.User.LocationSharingPausedAt != null))
                .ToArray());

    private static string CreateToken()
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));
        return token.TrimEnd('=').Replace('+', '-').Replace('/', '_');
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
