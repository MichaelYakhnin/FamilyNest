using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Security.Cryptography;
using System.Text.Json;
using System.Net.Http.Json;
using FamilyNest.Domain.Entities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FamilyNest.Infrastructure.Notifications;

public sealed class ApnsPushProvider(
    HttpClient httpClient,
    IOptions<PushNotificationOptions> options) : IPushNotificationProvider
{
    private static readonly TimeSpan TokenLifetime = TimeSpan.FromMinutes(50);
    private readonly ApplePushOptions _options = options.Value.Apns;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private string? _providerToken;
    private DateTimeOffset _tokenExpiresAt;

    public DevicePlatform Platform => DevicePlatform.Ios;

    public async Task<PushDeliveryResult> SendAsync(
        NotificationDevice device,
        PendingPushNotification notification,
        CancellationToken cancellationToken)
    {
        var host = _options.UseSandbox
            ? "https://api.sandbox.push.apple.com"
            : "https://api.push.apple.com";
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"{host}/3/device/{Uri.EscapeDataString(device.Token)}")
        {
            Version = HttpVersion.Version20,
            VersionPolicy = HttpVersionPolicy.RequestVersionExact,
            Content = JsonContent.Create(CreatePayload(notification))
        };
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "bearer", await GetProviderTokenAsync(cancellationToken));
        request.Headers.TryAddWithoutValidation("apns-topic", _options.BundleId);
        request.Headers.TryAddWithoutValidation("apns-push-type", "alert");
        request.Headers.TryAddWithoutValidation("apns-priority", "10");

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return PushDeliveryResult.Delivered;
        }

        if (response.StatusCode == HttpStatusCode.Gone
            || await IsInvalidDeviceTokenAsync(response, cancellationToken))
        {
            return PushDeliveryResult.InvalidDeviceToken;
        }

        throw new HttpRequestException(
            $"APNs returned HTTP {(int)response.StatusCode}.",
            inner: null,
            response.StatusCode);
    }

    private async Task<string> GetProviderTokenAsync(CancellationToken cancellationToken)
    {
        if (_providerToken is not null && _tokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(2))
        {
            return _providerToken;
        }

        await _tokenLock.WaitAsync(cancellationToken);
        try
        {
            if (_providerToken is not null && _tokenExpiresAt > DateTimeOffset.UtcNow.AddMinutes(2))
            {
                return _providerToken;
            }

            using var key = ECDsa.Create();
            key.ImportFromPem(_options.PrivateKey.Replace("\\n", "\n", StringComparison.Ordinal));
            var signingKey = new ECDsaSecurityKey(key) { KeyId = _options.KeyId };
            var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.EcdsaSha256);
            var header = new JwtHeader(credentials) { ["kid"] = _options.KeyId };
            var payload = new JwtPayload
            {
                ["iss"] = _options.TeamId,
                ["iat"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
            };
            var jwt = new JwtSecurityToken(header, payload);
            _providerToken = new JwtSecurityTokenHandler().WriteToken(jwt);
            _tokenExpiresAt = DateTimeOffset.UtcNow.Add(TokenLifetime);
            return _providerToken;
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private static Dictionary<string, object> CreatePayload(PendingPushNotification notification)
    {
        var payload = JsonSerializer.Deserialize<Dictionary<string, string>>(notification.DataJson)
            ?? [];
        var result = new Dictionary<string, object>
        {
            ["aps"] = new
            {
                alert = new { title = notification.Title, body = notification.Body },
                sound = "default"
            }
        };
        foreach (var item in payload)
        {
            result[item.Key] = item.Value;
        }

        return result;
    }

    private static async Task<bool> IsInvalidDeviceTokenAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.StatusCode != HttpStatusCode.BadRequest)
        {
            return false;
        }

        await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken);
        return document.RootElement.TryGetProperty("reason", out var reason)
            && reason.GetString() == "BadDeviceToken";
    }
}
