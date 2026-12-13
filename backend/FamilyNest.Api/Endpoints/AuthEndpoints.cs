using System.ComponentModel.DataAnnotations;
using FamilyNest.Application.Auth;
using System.Security.Claims;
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

        group.MapPost("/password-reset-codes", CreatePasswordResetCodeAsync)
            .RequireAuthorization()
            .WithName("CreatePasswordResetCode")
            .WithSummary("Create a password reset code for a family member")
            .WithDescription("For a member who forgot their password: the caller passes the code on. "
                + "It is valid for one hour and stops working after 5 wrong guesses; "
                + "at most 5 codes a day per member.")
            .Produces<PasswordResetCodeResponse>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/reset-password", ResetPasswordAsync)
            .WithName("ResetPassword")
            .WithSummary("Set a new password with a reset code from a family member")
            .WithDescription("Signs out all existing sessions and returns a new one.")
            .Produces<AuthSessionResponse>()
            .ProducesValidationProblem();

        group.MapPost("/change-password", ChangePasswordAsync)
            .RequireAuthorization()
            .WithName("ChangePassword")
            .WithSummary("Change the signed-in user's password")
            .WithDescription("Signs out all other sessions and returns a new one.")
            .Produces<AuthSessionResponse>()
            .Produces(StatusCodes.Status401Unauthorized)
            .ProducesValidationProblem();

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

    private static async Task<Results<
        Ok<PasswordResetCodeResponse>,
        UnauthorizedHttpResult,
        NotFound,
        ProblemHttpResult>> CreatePasswordResetCodeAsync(
        CreatePasswordResetCodeRequest request,
        ClaimsPrincipal principal,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var requesterId = CurrentUser.GetId(principal);
        if (requesterId is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await authService.CreatePasswordResetCodeAsync(
            requesterId.Value, request.UserId, cancellationToken);
        return result.Status switch
        {
            PasswordResetCodeStatus.Created =>
                TypedResults.Ok(new PasswordResetCodeResponse(result.Code!, result.ExpiresAt!.Value)),
            PasswordResetCodeStatus.TooManyCodes => TypedResults.Problem(
                statusCode: StatusCodes.Status429TooManyRequests,
                title: "Too many reset codes",
                detail: "This member already got the most reset codes allowed today. Try again tomorrow."),
            _ => TypedResults.NotFound()
        };
    }

    private static async Task<Results<
        Ok<AuthSessionResponse>,
        ValidationProblem>> ResetPasswordAsync(
        ResetPasswordRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        if (!IsEmailAddress(request.Email))
        {
            return InvalidEmail();
        }

        if (request.Code.Length != 6 || !request.Code.All(char.IsAsciiDigit))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["code"] = ["The code has six digits."]
            });
        }

        var result = await authService.ResetPasswordAsync(
            request.Email,
            request.Code,
            request.NewPassword,
            cancellationToken);

        if (result.Session is not null)
        {
            return TypedResults.Ok(AuthSessionResponse.From(result.Session));
        }

        return TypedResults.ValidationProblem(result.Rejected
            ? new Dictionary<string, string[]>
            {
                ["code"] = ["The code is wrong or has expired. Request a new one."]
            }
            : new Dictionary<string, string[]>
            {
                ["newPassword"] = result.PasswordErrors.ToArray()
            });
    }

    private static async Task<Results<
        Ok<AuthSessionResponse>,
        UnauthorizedHttpResult,
        ValidationProblem>> ChangePasswordAsync(
        ChangePasswordRequest request,
        ClaimsPrincipal principal,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        var result = await authService.ChangePasswordAsync(
            userId.Value, request.CurrentPassword, request.NewPassword, cancellationToken);
        return result.Session is not null
            ? TypedResults.Ok(AuthSessionResponse.From(result.Session))
            : TypedResults.ValidationProblem(result.Rejected
                ? new Dictionary<string, string[]>
                {
                    ["currentPassword"] = ["The current password is wrong, or the account is temporarily locked."]
                }
                : new Dictionary<string, string[]>
                {
                    ["newPassword"] = result.PasswordErrors.ToArray()
                });
    }

    private static bool IsEmailAddress(string email) =>
        new EmailAddressAttribute().IsValid(email);

    private static ValidationProblem InvalidEmail() =>
        TypedResults.ValidationProblem(new Dictionary<string, string[]>
        {
            ["email"] = ["Enter a valid email address."]
        });
}

/// <summary>Payload for creating a reset code for a family member.</summary>
public sealed record CreatePasswordResetCodeRequest
{
    [Required]
    public required Guid UserId { get; init; }
}

/// <summary>A one-time reset code to pass on, and when it stops working.</summary>
public sealed record PasswordResetCodeResponse(string Code, DateTimeOffset ExpiresAt);

/// <summary>Payload for changing the signed-in user's password.</summary>
public sealed record ChangePasswordRequest
{
    [Required]
    public required string CurrentPassword { get; init; }

    [Required]
    public required string NewPassword { get; init; }
}

/// <summary>Payload for setting a new password with a reset code.</summary>
public sealed record ResetPasswordRequest
{
    [Required, EmailAddress]
    public required string Email { get; init; }

    [Required, StringLength(6, MinimumLength = 6)]
    public required string Code { get; init; }

    [Required]
    public required string NewPassword { get; init; }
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
