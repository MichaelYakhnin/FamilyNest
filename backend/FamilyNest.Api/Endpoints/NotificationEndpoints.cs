using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using FamilyNest.Application.Notifications;
using FamilyNest.Application.Realtime;
using FamilyNest.Domain.Entities;
using Microsoft.AspNetCore.Http.HttpResults;

namespace FamilyNest.Api.Endpoints;

public static class NotificationEndpoints
{
    public static RouteGroupBuilder MapNotificationEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/notifications")
            .WithTags("Notifications")
            .RequireAuthorization();

        group.MapPost("/devices", RegisterDeviceAsync)
            .WithName("RegisterNotificationDevice")
            .WithSummary("Register a push notification device")
            .WithDescription("Registers or updates the authenticated user's FCM or APNs device token.")
            .Produces<DeviceRegistrationResponse>()
            .ProducesValidationProblem()
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapDelete("/devices/{id:guid}", RemoveDeviceAsync)
            .WithName("RemoveNotificationDevice")
            .WithSummary("Remove a push notification device")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status404NotFound)
            .Produces(StatusCodes.Status401Unauthorized);

        group.MapPost("/sos", ActivateSosAsync)
            .WithName("ActivateSos")
            .WithSummary("Alert the authenticated user's family")
            .Produces(StatusCodes.Status204NoContent)
            .Produces(StatusCodes.Status401Unauthorized);

        return group;
    }

    private static async Task<Results<Ok<DeviceRegistrationResponse>, ValidationProblem, UnauthorizedHttpResult>>
        RegisterDeviceAsync(
            RegisterNotificationDeviceRequest request,
            HttpContext context,
            ClaimsPrincipal principal,
            INotificationService notificationService,
            CancellationToken cancellationToken)
    {
        context.Response.Headers.CacheControl = "no-store";
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        var errors = new Dictionary<string, string[]>();
        var platform = DevicePlatform.Android;
        if (string.IsNullOrWhiteSpace(request.Platform)
            || !Enum.TryParse<DevicePlatform>(request.Platform, ignoreCase: true, out platform)
            || !Enum.IsDefined(platform))
        {
            errors[nameof(request.Platform)] = ["Platform must be Android or iOS."];
        }

        if (string.IsNullOrWhiteSpace(request.Token) || request.Token.Length > 4096)
        {
            errors[nameof(request.Token)] = ["A device token of 1 to 4096 characters is required."];
        }

        if (errors.Count != 0)
        {
            return TypedResults.ValidationProblem(errors);
        }

        var platformName = platform == DevicePlatform.Ios ? "iOS" : "Android";
        var registration = await notificationService.RegisterDeviceAsync(
            userId.Value, platformName, request.Token!.Trim(), cancellationToken);
        return TypedResults.Ok(registration);
    }

    private static async Task<Results<NoContent, NotFound, UnauthorizedHttpResult>>
        RemoveDeviceAsync(
            Guid id,
            ClaimsPrincipal principal,
            INotificationService notificationService,
            CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        return await notificationService.RemoveDeviceAsync(userId.Value, id, cancellationToken)
            ? TypedResults.NoContent()
            : TypedResults.NotFound();
    }

    private static async Task<Results<NoContent, UnauthorizedHttpResult>> ActivateSosAsync(
        ClaimsPrincipal principal,
        INotificationService notificationService,
        IRealtimePublisher realtimePublisher,
        CancellationToken cancellationToken)
    {
        var userId = CurrentUser.GetId(principal);
        if (userId is null)
        {
            return TypedResults.Unauthorized();
        }

        var occurredAt = DateTimeOffset.UtcNow;
        await notificationService.QueueSosAsync(userId.Value, cancellationToken);
        await realtimePublisher.SOSActivatedAsync(userId.Value, occurredAt, cancellationToken);
        return TypedResults.NoContent();
    }
}

/// <summary>Push token registered for the authenticated user.</summary>
public sealed record RegisterNotificationDeviceRequest
{
    [Required]
    public required string Platform { get; init; }

    [Required, StringLength(4096)]
    public required string Token { get; init; }
}
