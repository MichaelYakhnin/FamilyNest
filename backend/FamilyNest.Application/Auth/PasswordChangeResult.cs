namespace FamilyNest.Application.Auth;

/// <summary>
/// Outcome of setting a new password: a new session, a rejected proof (a
/// wrong or expired reset code, or a wrong current password), or a new
/// password the policy rejects.
/// </summary>
public sealed record PasswordChangeResult(
    AuthSession? Session,
    bool Rejected,
    IReadOnlyList<string> PasswordErrors)
{
    public static PasswordChangeResult ProofRejected { get; } = new(null, true, []);
}

public enum PasswordResetCodeStatus
{
    Created,

    /// <summary>The user is not another member of one of the requester's families.</summary>
    NotFamilyMember,

    /// <summary>The daily limit of codes for this user is reached.</summary>
    TooManyCodes
}

/// <summary>A one-time code a family member passes on so the user can set a new password.</summary>
public sealed record PasswordResetCodeResult(
    PasswordResetCodeStatus Status,
    string? Code = null,
    DateTimeOffset? ExpiresAt = null);
