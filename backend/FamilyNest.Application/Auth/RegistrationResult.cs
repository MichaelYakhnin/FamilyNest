namespace FamilyNest.Application.Auth;

/// <summary>Represents registration success or identity validation failures.</summary>
public sealed record RegistrationResult(
    AuthSession? Session,
    IReadOnlyList<string> Errors,
    bool EmailAlreadyExists);
