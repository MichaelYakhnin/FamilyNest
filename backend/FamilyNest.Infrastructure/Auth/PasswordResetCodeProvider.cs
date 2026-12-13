using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FamilyNest.Domain.Entities;
using Microsoft.AspNetCore.Identity;

namespace FamilyNest.Infrastructure.Auth;

/// <summary>
/// Issues six-digit password reset codes that a family member passes on to a
/// user who forgot their password. A code is stored hashed, expires after
/// <see cref="Lifetime"/>, allows <see cref="MaxAttempts"/> wrong guesses and
/// stops working once the password changes (the security stamp changes).
/// Only a signed-in family member can create one, at most
/// <see cref="MaxCodesPerDay"/> a day per user, so guessing stays hopeless.
/// </summary>
public sealed class PasswordResetCodeProvider(TimeProvider timeProvider)
    : IUserTwoFactorTokenProvider<User>
{
    public const string ProviderName = "PasswordResetCode";
    public const int MaxAttempts = 5;
    public const int MaxCodesPerDay = 5;
    public static readonly TimeSpan Lifetime = TimeSpan.FromHours(1);

    // Stored in AspNetUserTokens, so no table of its own is needed.
    private const string LoginProvider = "FamilyNest";
    private const string TokenName = "PasswordResetCode";
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    /// <summary>Whether a new code may be created now, given the recent ones.</summary>
    public async Task<bool> CanIssueAsync(UserManager<User> manager, User user)
    {
        var state = await ReadAsync(manager, user);
        return state is null
            || timeProvider.GetUtcNow() - state.WindowStart >= Day
            || state.CodesInWindow < MaxCodesPerDay;
    }

    public async Task<string> GenerateAsync(string purpose, UserManager<User> manager, User user)
    {
        EnsureResetPurpose(purpose);
        var now = timeProvider.GetUtcNow();
        var previous = await ReadAsync(manager, user);
        var (windowStart, codesInWindow) = previous is null || now - previous.WindowStart >= Day
            ? (now, 1)
            : (previous.WindowStart, previous.CodesInWindow + 1);

        var code = RandomNumberGenerator.GetInt32(0, 1_000_000)
            .ToString("D6", CultureInfo.InvariantCulture);
        await WriteAsync(manager, user, new CodeState(
            Hash(code),
            await manager.GetSecurityStampAsync(user),
            now,
            Attempts: 0,
            windowStart,
            codesInWindow));
        return code;
    }

    public async Task<bool> ValidateAsync(
        string purpose,
        string token,
        UserManager<User> manager,
        User user)
    {
        EnsureResetPurpose(purpose);
        var state = await ReadAsync(manager, user);
        if (state is null
            || state.CodeHash is null
            || state.Attempts >= MaxAttempts
            || timeProvider.GetUtcNow() - state.IssuedAt > Lifetime
            || state.SecurityStamp != await manager.GetSecurityStampAsync(user))
        {
            return false;
        }

        if (CryptographicOperations.FixedTimeEquals(
                Convert.FromHexString(state.CodeHash),
                Convert.FromHexString(Hash(token.Trim()))))
        {
            return true;
        }

        await WriteAsync(manager, user, state with { Attempts = state.Attempts + 1 });
        return false;
    }

    public Task<bool> CanGenerateTwoFactorTokenAsync(UserManager<User> manager, User user) =>
        Task.FromResult(false);

    private static void EnsureResetPurpose(string purpose)
    {
        if (purpose != UserManager<User>.ResetPasswordTokenPurpose)
        {
            throw new NotSupportedException($"{ProviderName} only issues password reset codes.");
        }
    }

    private static async Task<CodeState?> ReadAsync(UserManager<User> manager, User user)
    {
        var json = await manager.GetAuthenticationTokenAsync(user, LoginProvider, TokenName);
        if (string.IsNullOrEmpty(json))
        {
            return null;
        }

        try
        {
            return JsonSerializer.Deserialize<CodeState>(json);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static async Task WriteAsync(UserManager<User> manager, User user, CodeState state)
    {
        var result = await manager.SetAuthenticationTokenAsync(
            user, LoginProvider, TokenName, JsonSerializer.Serialize(state));
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                "Could not store the password reset code: "
                + string.Join("; ", result.Errors.Select(error => error.Description)));
        }
    }

    private static string Hash(string code) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code)));

    private sealed record CodeState(
        string? CodeHash,
        string? SecurityStamp,
        DateTimeOffset IssuedAt,
        int Attempts,
        DateTimeOffset WindowStart,
        int CodesInWindow);
}
