namespace FamilyNest.Application.Auth;

public interface IAuthService
{
    Task<RegistrationResult> RegisterAsync(
        string email,
        string password,
        CancellationToken cancellationToken);

    Task<AuthSession?> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken);

    Task<AuthSession?> RefreshAsync(string refreshToken, CancellationToken cancellationToken);

    Task LogoutAsync(string refreshToken, CancellationToken cancellationToken);

    /// <summary>
    /// Creates a one-time password reset code for another member of one of
    /// the requester's families, for a user who forgot their password.
    /// </summary>
    Task<PasswordResetCodeResult> CreatePasswordResetCodeAsync(
        Guid requesterId,
        Guid userId,
        CancellationToken cancellationToken);

    /// <summary>Sets a new password with a reset code and signs the user in everywhere anew.</summary>
    Task<PasswordChangeResult> ResetPasswordAsync(
        string email,
        string code,
        string newPassword,
        CancellationToken cancellationToken);

    /// <summary>Changes a signed-in user's password; other sessions are signed out.</summary>
    Task<PasswordChangeResult> ChangePasswordAsync(
        Guid userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken);
}
