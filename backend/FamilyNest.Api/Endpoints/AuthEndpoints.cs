using System.ComponentModel.DataAnnotations;
using FamilyNest.Application.Auth;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FamilyNest.Api.Endpoints;

public static class AuthEndpoints
{
    public static RouteGroupBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/auth")
            .WithTags("Authentication");

        group.MapPost("/register", RegisterAsync)
            .WithName("Register")
            .WithSummary("Register an account")
            .WithDescription("Creates an account and returns access and refresh tokens. Email verification is not enabled yet.")
            .Produces<AuthSessionResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/login", LoginAsync)
            .WithName("Login")
            .WithSummary("Authenticate an account")
            .Produces<AuthSessionResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/refresh", RefreshAsync)
            .WithName("RefreshAuthentication")
            .WithSummary("Rotate a refresh token")
            .Produces<AuthSessionResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/logout", LogoutAsync)
            .WithName("Logout")
            .WithSummary("Revoke a refresh token")
            .Produces(StatusCodes.Status204NoContent);

        return group;
    }

    private static async Task<Results<
        Ok<AuthSessionResponse>,
        Conflict<ProblemDetails>,
        ValidationProblem>> RegisterAsync(
        RegisterRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var result = await authService.RegisterAsync(
            request.Email,
            request.Password,
            cancellationToken);

        if (result.Session is not null)
        {
            return TypedResults.Ok(AuthSessionResponse.From(result.Session));
        }

        if (result.EmailAlreadyExists)
        {
            return TypedResults.Conflict(new ProblemDetails
            {
                Status = StatusCodes.Status409Conflict,
                Title = "Email already registered",
                Detail = "An account with this email address already exists."
            });
        }

        return TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["registration"] = result.Errors.ToArray()
        });
    }

    private static async Task<Results<
        Ok<AuthSessionResponse>,
        UnauthorizedHttpResult>> LoginAsync(
        LoginRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var session = await authService.LoginAsync(
            request.Email,
            request.Password,
            cancellationToken);

        return session is null
            ? TypedResults.Unauthorized()
            : TypedResults.Ok(AuthSessionResponse.From(session));
    }

    private static async Task<Results<
        Ok<AuthSessionResponse>,
        UnauthorizedHttpResult>> RefreshAsync(
        RefreshRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var session = await authService.RefreshAsync(request.RefreshToken, cancellationToken);

        return session is null
            ? TypedResults.Unauthorized()
            : TypedResults.Ok(AuthSessionResponse.From(session));
    }

    private static async Task<NoContent> LogoutAsync(
        LogoutRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(request.RefreshToken, cancellationToken);
        return TypedResults.NoContent();
    }
}

/// <summary>Payload for creating an account.</summary>
public sealed record RegisterRequest
{
    [Required, EmailAddress]
    public required string Email { get; init; }

    [Required]
    public required string Password { get; init; }
}

/// <summary>Payload for signing in to an account.</summary>
public sealed record LoginRequest
{
    [Required, EmailAddress]
    public required string Email { get; init; }

    [Required]
    public required string Password { get; init; }
}

/// <summary>Payload for exchanging a refresh token.</summary>
public sealed record RefreshRequest
{
    [Required]
    public required string RefreshToken { get; init; }
}

/// <summary>Payload for revoking a refresh token.</summary>
public sealed record LogoutRequest
{
    [Required]
    public required string RefreshToken { get; init; }
}

/// <summary>Authentication tokens and their expiration times.</summary>
public sealed record AuthSessionResponse(
    string AccessToken,
    string RefreshToken,
    DateTimeOffset AccessTokenExpiresAt,
    DateTimeOffset RefreshTokenExpiresAt,
    bool EmailVerified)
{
    internal static AuthSessionResponse From(AuthSession session) =>
        new(
            session.AccessToken,
            session.RefreshToken,
            session.AccessTokenExpiresAt,
            session.RefreshTokenExpiresAt,
            session.EmailVerified);
}
