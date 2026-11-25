using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FamilyNest.Application.Families;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace FamilyNest.Api.Endpoints;

public static class FamilyEndpoints
{
    public static RouteGroupBuilder MapFamilyEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/families")
            .WithTags("Families")
            .RequireAuthorization();

        group.MapPost("/", CreateAsync)
            .WithName("CreateFamily")
            .WithSummary("Create a family")
            .Produces<FamilyResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem();

        group.MapGet("/", GetForUserAsync)
            .WithName("GetFamilies")
            .WithSummary("Get the current user's families and members")
            .Produces<IReadOnlyList<FamilyResponse>>();

        group.MapPost("/{id:guid}/invite", CreateInvitationAsync)
            .WithName("InviteFamilyMember")
            .WithSummary("Create a 72-hour family invitation")
            .Produces<FamilyInvitationResponse>()
            .Produces(StatusCodes.Status404NotFound);

        group.MapPost("/join", JoinAsync)
            .WithName("JoinFamily")
            .WithSummary("Join a family using an invitation token")
            .Produces<FamilyResponse>()
            .Produces(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<Results<
        Created<FamilyResponse>,
        UnauthorizedHttpResult,
        ValidationProblem>> CreateAsync(
        CreateFamilyRequest request,
        ClaimsPrincipal principal,
        IFamilyService familyService,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        var name = request.Name.Trim();
        if (name.Length is 0 or > 100)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.Name)] = ["Name must be between 1 and 100 characters."]
            });
        }

        var family = await familyService.CreateAsync(userId.Value, name, cancellationToken);
        return TypedResults.Created("/api/v1/families", family);
    }

    private static async Task<Results<
        Ok<IReadOnlyList<FamilyResponse>>,
        UnauthorizedHttpResult>> GetForUserAsync(
        ClaimsPrincipal principal,
        IFamilyService familyService,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        var families = await familyService.GetForUserAsync(userId.Value, cancellationToken);
        return TypedResults.Ok(families);
    }

    private static async Task<Results<
        Ok<FamilyInvitationResponse>,
        NotFound,
        UnauthorizedHttpResult>> CreateInvitationAsync(
        Guid id,
        ClaimsPrincipal principal,
        IFamilyService familyService,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        var invitation = await familyService.CreateInvitationAsync(
            userId.Value,
            id,
            cancellationToken);
        return invitation is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(invitation);
    }

    private static async Task<Results<
        Ok<FamilyResponse>,
        NotFound,
        ValidationProblem,
        UnauthorizedHttpResult>> JoinAsync(
        JoinFamilyRequest request,
        ClaimsPrincipal principal,
        IFamilyService familyService,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(request.Token))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.Token)] = ["An invitation token is required."]
            });
        }

        var family = await familyService.JoinAsync(
            userId.Value,
            request.Token,
            cancellationToken);
        return family is null
            ? TypedResults.NotFound()
            : TypedResults.Ok(family);
    }

}

/// <summary>Payload for creating a family.</summary>
public sealed record CreateFamilyRequest
{
    [Required, StringLength(100)]
    public required string Name { get; init; }
}

/// <summary>Payload for joining a family with an invitation token.</summary>
public sealed record JoinFamilyRequest
{
    [Required]
    public required string Token { get; init; }
}
