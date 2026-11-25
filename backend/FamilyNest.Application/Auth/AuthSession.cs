namespace FamilyNest.Application.Auth;

/// <summary>Contains the credentials returned after successful authentication.</summary>
public sealed record AuthSession(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt,
    DateTimeOffset RefreshTokenExpiresAt,
    bool EmailVerified);
