using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FamilyNest.Application.Locations;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FamilyNest.Api.Endpoints;

public static class LocationEndpoints
{
    public static RouteGroupBuilder MapLocationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/location")
            .WithTags("Location")
            .RequireAuthorization();

        group.MapPost("/update", UpdateAsync)
            .WithName("UpdateLocation")
            .WithSummary("Store the authenticated user's location")
            .WithDescription("Stores a location snapshot for the authenticated user. Returns 409 while location sharing is paused.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/sharing", GetSharingAsync)
            .WithName("GetLocationSharing")
            .WithSummary("Get whether the authenticated user is sharing their location")
            .Produces<LocationSharingResponse>()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPut("/sharing", SetSharingAsync)
            .WithName("SetLocationSharing")
            .WithSummary("Pause or resume location sharing")
            .WithDescription("While paused, location uploads are rejected and the user is omitted from latest family locations. Pausing broadcasts SharingPaused to the user's families.")
            .Produces<LocationSharingResponse>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapGet("/latest", GetLatestAsync)
            .WithName("GetLatestFamilyLocations")
            .WithSummary("Get the latest locations of family members")
            .WithDescription("Requires a familyId. Returns the latest point for each member with a recorded location; callers must belong to the family.")
            .Produces<IReadOnlyList<LatestLocationResponse>>()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        group.MapGet("/history", GetHistoryAsync)
            .WithName("GetLocationHistory")
            .WithSummary("Get a family member's location history")
            .WithDescription("Requires familyId, userId, from and until. Both users must belong to the family. The interval is [from, until) and must be at most 24 hours.")
            .Produces<IReadOnlyList<LocationHistoryResponse>>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status404NotFound);

        return group;
    }

    private static async Task<Results<Ok<IReadOnlyList<LocationHistoryResponse>>, ValidationProblem, NotFound, UnauthorizedHttpResult>>
        GetHistoryAsync(
            Guid familyId,
            Guid userId,
            DateTimeOffset from,
            DateTimeOffset until,
            HttpContext httpContext,
            ClaimsPrincipal principal,
            ILocationService locationService,
            CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        var callerId = CurrentUser.GetId(principal);
        if (callerId is null)
        {
            return TypedResults.Unauthorized();
        }

        if (until <= from || until - from > TimeSpan.FromHours(24))
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["interval"] = ["Until must be after from, and the interval must not exceed 24 hours."]
            });
        }

        var history = await locationService.GetHistoryAsync(
            callerId.Value, familyId, userId, from, until, cancellationToken);
        return history is null ? TypedResults.NotFound() : TypedResults.Ok(history);
    }

    private static async Task<Results<Ok<IReadOnlyList<LatestLocationResponse>>, NotFound, UnauthorizedHttpResult>>
        GetLatestAsync(
            Guid familyId,
            HttpContext httpContext,
            ClaimsPrincipal principal,
            ILocationService locationService,
            CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        var locations = await locationService.GetLatestAsync(userId.Value, familyId, cancellationToken);
        return locations is null ? TypedResults.NotFound() : TypedResults.Ok(locations);
    }

    private static async Task<Results<Ok<LocationSharingResponse>, UnauthorizedHttpResult>> GetSharingAsync(
        HttpContext httpContext,
        ClaimsPrincipal principal,
        ILocationService locationService,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        return TypedResults.Ok(await locationService.GetSharingAsync(userId.Value, cancellationToken));
    }

    private static async Task<Results<Ok<LocationSharingResponse>, ValidationProblem, UnauthorizedHttpResult>> SetSharingAsync(
        SetLocationSharingRequest request,
        HttpContext httpContext,
        ClaimsPrincipal principal,
        ILocationService locationService,
        CancellationToken cancellationToken)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        if (request.Paused is not bool paused)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                [nameof(request.Paused)] = ["Paused is required."]
            });
        }

        return TypedResults.Ok(
            await locationService.SetSharingPausedAsync(userId.Value, paused, cancellationToken));
    }

    private static async Task<Results<NoContent, ValidationProblem, ProblemHttpResult, UnauthorizedHttpResult>> UpdateAsync(
        UpdateLocationRequest request,
        ClaimsPrincipal principal,
        ILocationService locationService,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        if (request.Latitude is not double latitude
            || request.Longitude is not double longitude
            || request.Accuracy is not double accuracy
            || request.BatteryLevel is not int batteryLevel
            || request.RecordedAt is not DateTimeOffset recordedAt)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["location"] = ["Latitude, longitude, accuracy, batteryLevel and recordedAt are required."]
            });
        }

        var errors = new Dictionary<string, string[]>();
        if (!double.IsFinite(latitude) || latitude is < -90 or > 90)
        {
            errors[nameof(request.Latitude)] = ["Latitude must be between -90 and 90."];
        }

        if (!double.IsFinite(longitude) || longitude is < -180 or > 180)
        {
            errors[nameof(request.Longitude)] = ["Longitude must be between -180 and 180."];
        }

        if (batteryLevel is < 0 or > 100)
        {
            errors[nameof(request.BatteryLevel)] = ["Battery level must be between 0 and 100."];
        }

        if (errors.Count != 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var stored = await locationService.StoreAsync(
            userId.Value,
            new LocationUpdate(
                latitude,
                longitude,
                accuracy,
                batteryLevel,
                recordedAt),
            cancellationToken);

        if (!stored)
        {
            return TypedResults.Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: "Location sharing is paused",
                detail: "Resume location sharing before uploading locations.");
        }

        return TypedResults.NoContent();
    }
}

/// <summary>Payload for pausing or resuming location sharing.</summary>
public sealed record SetLocationSharingRequest
{
    [Required]
    public bool? Paused { get; init; }
}

/// <summary>Location reading recorded by the authenticated user's device.</summary>
public sealed record UpdateLocationRequest
{
    [Required, Range(-90, 90)]
    public double? Latitude { get; init; }

    [Required, Range(-180, 180)]
    public double? Longitude { get; init; }

    [Required]
    public double? Accuracy { get; init; }

    [Required]
    public int? BatteryLevel { get; init; }

    [Required]
    public DateTimeOffset? RecordedAt { get; init; }
}
