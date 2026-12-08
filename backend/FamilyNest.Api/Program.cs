using System.Text;
using FamilyNest.Api.Endpoints;
using FamilyNest.Api.OpenApi;
using FamilyNest.Api.Realtime;
using FamilyNest.Application.Auth;
using FamilyNest.Application.Realtime;
using FamilyNest.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.AddFilter("Microsoft.AspNetCore.Hosting.Diagnostics", LogLevel.Warning);
// Also send logs to Seq when Seq:ServerUrl is set (Docker Compose sets it);
// without it, logs go to the console only.
var seq = builder.Configuration.GetSection("Seq");
if (!string.IsNullOrWhiteSpace(seq["ServerUrl"]))
{
    builder.Logging.AddSeq(seq);
}
builder.Services.AddOpenApi(OpenApiDocumentation.Configure);
builder.Services.AddSignalR();
builder.Services.AddScoped<IRealtimePublisher, SignalRRealtimePublisher>();
builder.Services.AddProblemDetails();
builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = false);
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .Validate(options =>
            !string.IsNullOrWhiteSpace(options.Issuer)
            && !string.IsNullOrWhiteSpace(options.Audience)
            && Encoding.UTF8.GetByteCount(options.SigningKey) >= 32
            && options.AccessTokenMinutes > 0
            && options.RefreshTokenDays > 0,
        "JWT issuer, audience, a signing key of at least 32 bytes, and positive token lifetimes are required.")
    .ValidateOnStart();

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
    ?? new JwtOptions();

builder.Services.AddFamilyNestInfrastructure(builder.Configuration);

// Browser clients (the Expo web build) need CORS; native apps do not.
// SignalR's JavaScript client sends credentials, so the policy must name
// explicit origins rather than using a wildcard.
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
if (corsOrigins.Length > 0)
{
    builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
        policy.WithOrigins(corsOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials()));
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                if (HttpMethods.IsGet(context.Request.Method)
                    && context.Request.Path == "/hubs/location"
                    && string.IsNullOrEmpty(context.Request.Headers.Authorization)
                    && context.Request.Query.TryGetValue("access_token", out var accessToken))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            }
        };
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };
    });
builder.Services.AddAuthorization();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options =>
        options.AddPreferredSecuritySchemes(JwtBearerDefaults.AuthenticationScheme));
}

app.UseHttpsRedirection();
if (corsOrigins.Length > 0)
{
    app.UseCors();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapAuthEndpoints();
app.MapFamilyEndpoints();
app.MapLocationEndpoints();
app.MapPlaceEndpoints();
app.MapNotificationEndpoints();
app.MapHub<LocationHub>("/hubs/location", options =>
    options.CloseOnAuthenticationExpiration = true);

app.Run();

public partial class Program;
