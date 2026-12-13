using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using FamilyNest.Application.Auth;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FamilyNest.Infrastructure.Auth;

public sealed class AuthService(
    UserManager<User> userManager,
    ApplicationDbContext dbContext,
    IOptions<JwtOptions> jwtOptions,
    PasswordResetCodeProvider resetCodes,
    TimeProvider timeProvider) : IAuthService
{
    /// <summary>
    /// How long a rotated refresh token still works if the client never used
    /// the token that replaced it, for example because the refresh response
    /// was lost on a mobile network. Without this the app signs the user out.
    /// </summary>
    public static readonly TimeSpan RotatedTokenGracePeriod = TimeSpan.FromHours(24);

    private readonly JwtOptions _jwt = jwtOptions.Value;

    public async Task<RegistrationResult> RegisterAsync(
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            Email = email,
            UserName = email,
            EmailConfirmed = false
        };

        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            var errors = createResult.Errors.Select(error => error.Description).ToArray();
            var duplicateEmail = createResult.Errors.Any(error =>
                error.Code is "DuplicateEmail" or "DuplicateUserName");
            return new RegistrationResult(null, errors, duplicateEmail);
        }

        var session = await CreateSessionAsync(user, cancellationToken);
        return new RegistrationResult(session, [], false);
    }

    public async Task<AuthSession?> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return null;
        }

        if (await userManager.IsLockedOutAsync(user))
        {
            return null;
        }

        if (!await userManager.CheckPasswordAsync(user, password))
        {
            await userManager.AccessFailedAsync(user);
            return null;
        }

        await userManager.ResetAccessFailedCountAsync(user);
        return await CreateSessionAsync(user, cancellationToken);
    }

    public async Task<AuthSession?> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        var tokenHash = HashToken(refreshToken);
        var storedToken = await dbContext.RefreshTokens
            .Include(token => token.User)
            .SingleOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

        var now = timeProvider.GetUtcNow();
        if (storedToken is null || storedToken.ExpiresAt <= now)
        {
            return null;
        }

        if (storedToken.RevokedAt is null)
        {
            storedToken.RevokedAt = now;
        }
        else
        {
            // A rotated token is accepted again only while its replacement has
            // never been used: then the client most likely never received it.
            // Its unused replacement is revoked so only one session continues.
            var replacement = storedToken.ReplacedByTokenId is { } replacementId
                && now - storedToken.RevokedAt.Value <= RotatedTokenGracePeriod
                    ? await dbContext.RefreshTokens.SingleOrDefaultAsync(
                        token => token.Id == replacementId, cancellationToken)
                    : null;
            if (replacement is null || replacement.RevokedAt is not null)
            {
                return null;
            }

            replacement.RevokedAt = now;
        }

        var session = CreateSession(storedToken.User, now);
        storedToken.ReplacedByTokenId = session.RefreshTokenEntity.Id;
        dbContext.RefreshTokens.Add(session.RefreshTokenEntity);
        await dbContext.SaveChangesAsync(cancellationToken);

        return session.AuthSession;
    }

    public async Task LogoutAsync(string refreshToken, CancellationToken cancellationToken)
    {
        var tokenHash = HashToken(refreshToken);
        var storedToken = await dbContext.RefreshTokens
            .SingleOrDefaultAsync(token => token.TokenHash == tokenHash, cancellationToken);

        if (storedToken is null || storedToken.RevokedAt is not null)
        {
            return;
        }

        storedToken.RevokedAt = timeProvider.GetUtcNow();
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<PasswordResetCodeResult> CreatePasswordResetCodeAsync(
        Guid requesterId,
        Guid userId,
        CancellationToken cancellationToken)
    {
        var sharesFamily = requesterId != userId
            && await dbContext.FamilyMembers.AnyAsync(
                requester => requester.UserId == requesterId
                    && dbContext.FamilyMembers.Any(member =>
                        member.FamilyId == requester.FamilyId && member.UserId == userId),
                cancellationToken);
        var user = sharesFamily ? await userManager.FindByIdAsync(userId.ToString()) : null;
        if (user is null)
        {
            return new PasswordResetCodeResult(PasswordResetCodeStatus.NotFamilyMember);
        }

        if (!await resetCodes.CanIssueAsync(userManager, user))
        {
            return new PasswordResetCodeResult(PasswordResetCodeStatus.TooManyCodes);
        }

        var code = await userManager.GeneratePasswordResetTokenAsync(user);
        return new PasswordResetCodeResult(
            PasswordResetCodeStatus.Created,
            code,
            timeProvider.GetUtcNow() + PasswordResetCodeProvider.Lifetime);
    }

    public async Task<PasswordChangeResult> ResetPasswordAsync(
        string email,
        string code,
        string newPassword,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user is null)
        {
            return PasswordChangeResult.ProofRejected;
        }

        var result = await userManager.ResetPasswordAsync(user, code, newPassword);
        if (!result.Succeeded)
        {
            return FailedChange(result, nameof(IdentityErrorDescriber.InvalidToken));
        }

        // A lockout from wrong passwords should not block the new one.
        await userManager.ResetAccessFailedCountAsync(user);
        await userManager.SetLockoutEndDateAsync(user, null);
        return await StartFreshSessionAsync(user, cancellationToken);
    }

    public async Task<PasswordChangeResult> ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken)
    {
        var user = await userManager.FindByIdAsync(userId.ToString());
        if (user is null || await userManager.IsLockedOutAsync(user))
        {
            return PasswordChangeResult.ProofRejected;
        }

        // Wrong guesses count towards the lockout, as at sign-in.
        if (!await userManager.CheckPasswordAsync(user, currentPassword))
        {
            await userManager.AccessFailedAsync(user);
            return PasswordChangeResult.ProofRejected;
        }

        var result = await userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            return FailedChange(result, nameof(IdentityErrorDescriber.PasswordMismatch));
        }

        await userManager.ResetAccessFailedCountAsync(user);
        return await StartFreshSessionAsync(user, cancellationToken);
    }

    private static PasswordChangeResult FailedChange(IdentityResult result, string rejectedProofCode) =>
        result.Errors.Any(error => error.Code == rejectedProofCode)
            ? PasswordChangeResult.ProofRejected
            : new PasswordChangeResult(null, false, result.Errors.Select(error => error.Description).ToArray());

    /// <summary>
    /// After a password change, signs out every session (whoever knew the old
    /// password) and returns a new one for this device.
    /// </summary>
    private async Task<PasswordChangeResult> StartFreshSessionAsync(
        User user,
        CancellationToken cancellationToken)
    {
        // Loaded rather than bulk-updated so tracked tokens see the change too.
        var now = timeProvider.GetUtcNow();
        var activeTokens = await dbContext.RefreshTokens
            .Where(token => token.UserId == user.Id && token.RevokedAt == null)
            .ToListAsync(cancellationToken);
        foreach (var token in activeTokens)
        {
            token.RevokedAt = now;
        }

        // Saves the revocations together with the new session.
        return new PasswordChangeResult(await CreateSessionAsync(user, cancellationToken), false, []);
    }

    private async Task<AuthSession> CreateSessionAsync(
        User user,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var session = CreateSession(user, now);
        dbContext.RefreshTokens.Add(session.RefreshTokenEntity);
        await dbContext.SaveChangesAsync(cancellationToken);
        return session.AuthSession;
    }

    private (AuthSession AuthSession, RefreshToken RefreshTokenEntity) CreateSession(
        User user,
        DateTimeOffset now)
    {
        var accessTokenExpiresAt = now.AddMinutes(_jwt.AccessTokenMinutes);
        var refreshTokenExpiresAt = now.AddDays(_jwt.RefreshTokenDays);
        var refreshToken = Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));

        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email!),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var signingCredentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_jwt.SigningKey)),
            SecurityAlgorithms.HmacSha256);

        var jwt = new JwtSecurityToken(
            issuer: _jwt.Issuer,
            audience: _jwt.Audience,
            claims: claims,
            notBefore: now.UtcDateTime,
            expires: accessTokenExpiresAt.UtcDateTime,
            signingCredentials: signingCredentials);

        return (
            new AuthSession(
                new JwtSecurityTokenHandler().WriteToken(jwt),
                refreshToken,
                accessTokenExpiresAt,
                refreshTokenExpiresAt,
                user.EmailConfirmed),
            new RefreshToken
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                TokenHash = HashToken(refreshToken),
                CreatedAt = now,
                ExpiresAt = refreshTokenExpiresAt
            });
    }

    private static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
