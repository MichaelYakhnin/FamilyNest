using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi.Any;
using Microsoft.OpenApi.Models;

namespace FamilyNest.Api.OpenApi;

public static class OpenApiDocumentation
{
    public static void Configure(OpenApiOptions options)
    {
        options.AddDocumentTransformer((document, _, _) =>
        {
            document.Info.Title = "FamilyNest API";
            document.Info.Version = "v1";
            document.Info.Description = "Family location sharing API.";
            document.Components ??= new OpenApiComponents();
            document.Components.SecuritySchemes[JwtBearerDefaults.AuthenticationScheme] =
                new OpenApiSecurityScheme
                {
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    Description = "Enter the access token returned by the login endpoint."
                };
            return Task.CompletedTask;
        });

        options.AddOperationTransformer((operation, context, _) =>
        {
            var endpointMetadata = context.Description.ActionDescriptor.EndpointMetadata;
            if (endpointMetadata.OfType<IAuthorizeData>().Any()
                && !endpointMetadata.OfType<IAllowAnonymous>().Any())
            {
                operation.Security.Add(new OpenApiSecurityRequirement
                {
                    [new OpenApiSecurityScheme
                    {
                        Reference = new OpenApiReference
                        {
                            Type = ReferenceType.SecurityScheme,
                            Id = JwtBearerDefaults.AuthenticationScheme
                        }
                    }] = new List<string>()
                });
                operation.Responses.TryAdd(
                    StatusCodes.Status401Unauthorized.ToString(),
                    new OpenApiResponse { Description = "Unauthorized" });
            }

            var example = GetRequestExample(
                context.Description.HttpMethod,
                context.Description.RelativePath);
            if (example is not null
                && operation.RequestBody?.Content.TryGetValue("application/json", out var content) == true)
            {
                content.Example = example;
            }

            return Task.CompletedTask;
        });
    }

    private static IOpenApiAny? GetRequestExample(string? method, string? relativePath) =>
        (method?.ToUpperInvariant(), relativePath?.Trim('/')) switch
        {
            ("POST", "api/v1/auth/register" or "api/v1/auth/login") => new OpenApiObject
            {
                ["email"] = new OpenApiString("parent@example.com"),
                ["password"] = new OpenApiString("StrongPassword!123")
            },
            ("POST", "api/v1/auth/refresh" or "api/v1/auth/logout") => new OpenApiObject
            {
                ["refreshToken"] = new OpenApiString("replace-with-refresh-token")
            },
            ("POST", "api/v1/families") => new OpenApiObject
            {
                ["name"] = new OpenApiString("The Nest")
            },
            ("POST", "api/v1/families/join") => new OpenApiObject
            {
                ["token"] = new OpenApiString("replace-with-family-invitation-token")
            },
            ("POST", "api/v1/location/update") => new OpenApiObject
            {
                ["latitude"] = new OpenApiDouble(32.11),
                ["longitude"] = new OpenApiDouble(34.89),
                ["accuracy"] = new OpenApiInteger(10),
                ["batteryLevel"] = new OpenApiInteger(83),
                ["recordedAt"] = new OpenApiString("2026-11-24T08:00:00Z")
            },
            ("PUT", "api/v1/location/sharing") => new OpenApiObject
            {
                ["paused"] = new OpenApiBoolean(true)
            },
            ("POST", "api/v1/places") => new OpenApiObject
            {
                ["familyId"] = new OpenApiString("00000000-0000-0000-0000-000000000000"),
                ["name"] = new OpenApiString("Home"),
                ["latitude"] = new OpenApiDouble(32.11),
                ["longitude"] = new OpenApiDouble(34.89),
                ["radiusMeters"] = new OpenApiInteger(150)
            },
            ("PUT", "api/v1/places/{id}") => new OpenApiObject
            {
                ["name"] = new OpenApiString("Home"),
                ["latitude"] = new OpenApiDouble(32.12),
                ["longitude"] = new OpenApiDouble(34.9),
                ["radiusMeters"] = new OpenApiInteger(200)
            },
            ("POST", "api/v1/notifications/devices") => new OpenApiObject
            {
                ["platform"] = new OpenApiString("Android"),
                ["token"] = new OpenApiString("replace-with-fcm-device-token")
            },
            _ => null
        };
}
