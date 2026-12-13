using FamilyNest.Application.Auth;
using FamilyNest.Application.Families;
using FamilyNest.Application.Geofences;
using FamilyNest.Application.Locations;
using FamilyNest.Application.Notifications;
using FamilyNest.Application.Places;
using FamilyNest.Application.Realtime;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Auth;
using FamilyNest.Infrastructure.Data;
using FamilyNest.Infrastructure.Families;
using FamilyNest.Infrastructure.Geofences;
using FamilyNest.Infrastructure.Locations;
using FamilyNest.Infrastructure.Notifications;
using FamilyNest.Infrastructure.Places;
using FamilyNest.Infrastructure.Retention;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace FamilyNest.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddFamilyNestInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var connectionString =
            configuration.GetConnectionString("DefaultConnection")
            ?? "Host=localhost;Database=familynest";

        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(
                connectionString,
                postgres => postgres.UseNetTopologySuite()));
        services.AddOptions<PushNotificationOptions>()
            .Bind(configuration.GetSection(PushNotificationOptions.SectionName))
            .Validate(IsValidNotificationOptions,
                "A valid battery threshold and FCM/APNs credentials are required when notifications are enabled.")
            .ValidateOnStart();
        services.AddOptions<DataRetentionOptions>()
            .Bind(configuration.GetSection(DataRetentionOptions.SectionName))
            .Validate(retention => retention.LocationHistoryDays >= 1,
                "DataRetention:LocationHistoryDays must be at least 1.")
            .ValidateOnStart();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(10)
        })
        {
            Timeout = TimeSpan.FromSeconds(30)
        });

        services.AddIdentityCore<User>(options =>
            {
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = false;
                options.Password.RequiredLength = 12;
                options.Password.RequireDigit = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireNonAlphanumeric = true;
                options.Lockout.AllowedForNewUsers = true;
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
                options.Tokens.PasswordResetTokenProvider = PasswordResetCodeProvider.ProviderName;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddTokenProvider<PasswordResetCodeProvider>(PasswordResetCodeProvider.ProviderName);

        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IFamilyService, FamilyService>();
        services.AddScoped<ILocationService, LocationService>();
        services.AddScoped<IPlaceService, PlaceService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddSingleton<FcmAccessTokenProvider>();
        services.AddSingleton<IPushNotificationProvider, FirebasePushProvider>();
        services.AddSingleton<IPushNotificationProvider, ApnsPushProvider>();
        services.AddScoped<PushNotificationDeliveryService>();
        services.AddScoped<IGeofenceService, GeofenceService>();
        services.AddHostedService<GeofenceBackgroundService>();
        services.AddHostedService<PushNotificationBackgroundService>();
        services.AddScoped<DataRetentionService>();
        services.AddHostedService<DataRetentionBackgroundService>();
        services.AddScoped<IFamilyMembershipReader, FamilyMembershipReader>();
        return services;
    }

    private static bool IsValidNotificationOptions(PushNotificationOptions options) =>
        options.LowBatteryThresholdPercent is >= 1 and <= 100
        && (!options.Enabled
            || (!string.IsNullOrWhiteSpace(options.Fcm.ProjectId)
                && !string.IsNullOrWhiteSpace(options.Fcm.ClientEmail)
                && !string.IsNullOrWhiteSpace(options.Fcm.PrivateKey)
                && !string.IsNullOrWhiteSpace(options.Apns.TeamId)
                && !string.IsNullOrWhiteSpace(options.Apns.KeyId)
                && !string.IsNullOrWhiteSpace(options.Apns.BundleId)
                && !string.IsNullOrWhiteSpace(options.Apns.PrivateKey)));
}
