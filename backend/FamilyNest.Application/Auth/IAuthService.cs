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
}
