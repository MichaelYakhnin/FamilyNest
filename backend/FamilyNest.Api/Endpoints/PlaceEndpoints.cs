using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FamilyNest.Application.Places;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FamilyNest.Api.Endpoints;

public static class PlaceEndpoints
{
    public static RouteGroupBuilder MapPlaceEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/places")
            .WithTags("Places")
            .RequireAuthorization();

        group.MapGet("/", GetForFamilyAsync)
            .WithName("GetFamilyPlaces")
            .WithSummary("List places in a family")
            .WithDescription("Requires familyId and family membership.")
            .Produces<IReadOnlyList<PlaceResponse>>()
            .Produces(StatusCodes.Status404NotFound);
        group.MapPost("/", CreateAsync)
            .WithName("CreatePlace")
            .WithSummary("Create a family place")
            .Produces<PlaceResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound);
        group.MapPut("/{id:guid}", UpdateAsync)
            .WithName("UpdatePlace")
            .WithSummary("Replace a family place")
            .Produces<PlaceResponse>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status404NotFound);
        group.MapDelete("/{id:guid}", DeleteAsync)
            .WithName("DeletePlace")
            .WithSummary("Delete a family place")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound);
        return group;
    }

    private static async Task<Results<Ok<IReadOnlyList<PlaceResponse>>, NotFound, UnauthorizedHttpResult>>
        GetForFamilyAsync(Guid familyId, HttpContext context, ClaimsPrincipal principal,
            IPlaceService service, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var userId = CurrentUser.GetId(principal);
        if (userId is null) return TypedResults.Unauthorized();
        var places = await service.GetForFamilyAsync(userId.Value, familyId, cancellationToken);
        return places is null ? TypedResults.NotFound() : TypedResults.Ok(places);
    }

    private static async Task<Results<Created<PlaceResponse>, ValidationProblem, NotFound, UnauthorizedHttpResult>>
        CreateAsync(CreatePlaceRequest request, HttpContext context, ClaimsPrincipal principal,
            IPlaceService service, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var userId = CurrentUser.GetId(principal);
        if (userId is null) return TypedResults.Unauthorized();
        var errors = Validate(request.Name, request.Latitude, request.Longitude, request.RadiusMeters);
        if (request.FamilyId is null || request.FamilyId == Guid.Empty)
            errors[nameof(request.FamilyId)] = ["A familyId is required."];
        if (errors.Count != 0) return TypedResults.ValidationProblem(errors);
        var place = await service.CreateAsync(userId.Value, request.FamilyId!.Value,
            new PlaceDetails(request.Name!.Trim(), request.Latitude!.Value, request.Longitude!.Value,
                request.RadiusMeters!.Value), cancellationToken);
        return place is null
            ? TypedResults.NotFound()
            : TypedResults.Created($"/api/v1/places/{place.Id}", place);
    }

    private static async Task<Results<Ok<PlaceResponse>, ValidationProblem, NotFound, UnauthorizedHttpResult>>
        UpdateAsync(Guid id, UpdatePlaceRequest request, HttpContext context, ClaimsPrincipal principal,
            IPlaceService service, CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var userId = CurrentUser.GetId(principal);
        if (userId is null) return TypedResults.Unauthorized();
        var errors = Validate(request.Name, request.Latitude, request.Longitude, request.RadiusMeters);
        if (errors.Count != 0) return TypedResults.ValidationProblem(errors);
        var place = await service.UpdateAsync(userId.Value, id,
            new PlaceDetails(request.Name!.Trim(), request.Latitude!.Value, request.Longitude!.Value,
                request.RadiusMeters!.Value), cancellationToken);
        return place is null ? TypedResults.NotFound() : TypedResults.Ok(place);
    }

    private static async Task<Results<NoContent, NotFound, UnauthorizedHttpResult>>
        DeleteAsync(Guid id, ClaimsPrincipal principal, IPlaceService service, CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetId(principal);
        if (userId is null) return TypedResults.Unauthorized();
        return await service.DeleteAsync(userId.Value, id, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static Dictionary<string, string[]> Validate(
        string? name, double? latitude, double? longitude, double? radiusMeters)
    {
        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(name) || name.Trim().Length > 100)
            errors[nameof(CreatePlaceRequest.Name)] = ["Name must be between 1 and 100 characters."];
        if (latitude is not double lat || !double.IsFinite(lat) || lat is < -90 or > 90)
            errors[nameof(CreatePlaceRequest.Latitude)] = ["Latitude must be between -90 and 90."];
        if (longitude is not double lon || !double.IsFinite(lon) || lon is < -180 or > 180)
            errors[nameof(CreatePlaceRequest.Longitude)] = ["Longitude must be between -180 and 180."];
        if (radiusMeters is not double radius || !double.IsFinite(radius) || radius <= 0)
            errors[nameof(CreatePlaceRequest.RadiusMeters)] = ["Radius must be a positive number of meters."];
        return errors;
    }
}

/// <summary>Payload for creating a place in a family.</summary>
public sealed record CreatePlaceRequest
{
    [Required] public Guid? FamilyId { get; init; }
    [Required, StringLength(100)] public string? Name { get; init; }
    [Required] public double? Latitude { get; init; }
    [Required] public double? Longitude { get; init; }
    [Required] public double? RadiusMeters { get; init; }
}

/// <summary>Payload for replacing a place's name, location and radius.</summary>
public sealed record UpdatePlaceRequest
{
    [Required, StringLength(100)] public string? Name { get; init; }
    [Required] public double? Latitude { get; init; }
    [Required] public double? Longitude { get; init; }
    [Required] public double? RadiusMeters { get; init; }
}
