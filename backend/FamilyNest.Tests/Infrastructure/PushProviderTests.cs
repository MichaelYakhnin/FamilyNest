using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using FamilyNest.Domain.Entities;
using FamilyNest.Infrastructure.Notifications;
using Microsoft.Extensions.Options;

namespace FamilyNest.Tests.Infrastructure;

public sealed class PushProviderTests
{
    [Fact]
    public async Task FirebaseProvider_SendsNotificationAndDataWithOAuthBearerToken()
    {
        using var rsa = RSA.Create(2048);
        var options = new PushNotificationOptions
        {
            Enabled = true,
            Fcm = new FirebasePushOptions
            {
                ProjectId = "family-nest-test",
                ClientEmail = "test@example.invalid",
                PrivateKey = rsa.ExportPkcs8PrivateKeyPem()
            }
        };
        var requests = new List<CapturedRequest>();
        var handler = new CapturingHandler(async (request, cancellationToken) =>
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            requests.Add(new CapturedRequest(
                request.RequestUri!.AbsoluteUri,
                request.Headers.Authorization?.ToString(),
                body));
            return request.RequestUri.AbsoluteUri == "https://oauth2.googleapis.com/token"
                ? JsonResponse("""{"access_token":"test-access-token","expires_in":3600}""")
                : new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var httpClient = new HttpClient(handler);
        var accessTokenProvider = new FcmAccessTokenProvider(httpClient, Options.Create(options));
        var provider = new FirebasePushProvider(httpClient, accessTokenProvider, Options.Create(options));

        var result = await provider.SendAsync(
            NewDevice(DevicePlatform.Android),
            NewNotification(),
            CancellationToken.None);

        Assert.Equal(PushDeliveryResult.Delivered, result);
        var tokenRequest = Assert.Single(
            requests, request => request.Uri == "https://oauth2.googleapis.com/token");
        var assertion = ParseForm(tokenRequest.Body)["assertion"];
        var assertionJwt = new JwtSecurityTokenHandler().ReadJwtToken(assertion);
        Assert.Equal("test@example.invalid", assertionJwt.Issuer);
        Assert.Contains(
            assertionJwt.Claims,
            claim => claim.Type == "scope"
                && claim.Value == "https://www.googleapis.com/auth/firebase.messaging");

        var fcmRequest = Assert.Single(requests, request => request.Uri.Contains("messages:send"));
        Assert.Equal("Bearer test-access-token", fcmRequest.Authorization);
        using var payload = JsonDocument.Parse(fcmRequest.Body);
        var message = payload.RootElement.GetProperty("message");
        Assert.Equal("device-token", message.GetProperty("token").GetString());
        Assert.Equal("Place arrival", message.GetProperty("notification").GetProperty("title").GetString());
        Assert.Equal("EnteredPlace", message.GetProperty("data").GetProperty("type").GetString());
    }

    [Fact]
    public async Task ApnsProvider_SendsSignedAlertWithCustomDataAtTheTopLevel()
    {
        using var ecdsa = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var options = new PushNotificationOptions
        {
            Enabled = true,
            Apns = new ApplePushOptions
            {
                TeamId = "test-team",
                KeyId = "test-key",
                BundleId = "com.example.familynest",
                PrivateKey = ecdsa.ExportPkcs8PrivateKeyPem(),
                UseSandbox = true
            }
        };
        CapturedRequest? sentRequest = null;
        var handler = new CapturingHandler(async (request, cancellationToken) =>
        {
            var body = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            sentRequest = new CapturedRequest(
                request.RequestUri!.AbsoluteUri,
                request.Headers.Authorization?.ToString(),
                body);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        using var httpClient = new HttpClient(handler);
        var provider = new ApnsPushProvider(httpClient, Options.Create(options));

        var result = await provider.SendAsync(
            NewDevice(DevicePlatform.Ios),
            NewNotification(),
            CancellationToken.None);

        Assert.Equal(PushDeliveryResult.Delivered, result);
        Assert.NotNull(sentRequest);
        Assert.StartsWith("https://api.sandbox.push.apple.com/3/device/", sentRequest.Uri);
        Assert.Equal("bearer", new AuthenticationHeaderValue(
            sentRequest.Authorization!.Split(' ')[0],
            sentRequest.Authorization.Split(' ')[1]).Scheme);

        var jwt = new JwtSecurityTokenHandler().ReadJwtToken(
            sentRequest.Authorization.Split(' ')[1]);
        Assert.Equal("test-team", jwt.Issuer);
        Assert.Equal("test-key", jwt.Header["kid"]);
        using var payload = JsonDocument.Parse(sentRequest.Body);
        Assert.Equal(
            "EnteredPlace",
            payload.RootElement.GetProperty("type").GetString());
        Assert.Equal(
            "Place arrival",
            payload.RootElement.GetProperty("aps").GetProperty("alert").GetProperty("title").GetString());
    }

    private static NotificationDevice NewDevice(DevicePlatform platform) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Platform = platform,
            Token = "device-token",
            TokenHash = "test-hash",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

    private static PendingPushNotification NewNotification() =>
        new()
        {
            Id = Guid.NewGuid(),
            DeviceId = Guid.NewGuid(),
            RecipientUserId = Guid.NewGuid(),
            Type = NotificationType.EnteredPlace,
            Title = "Place arrival",
            Body = "A family member arrived at Home.",
            DataJson = """{"type":"EnteredPlace","placeId":"test-place"}""",
            CreatedAt = DateTimeOffset.UtcNow,
            NextAttemptAt = DateTimeOffset.UtcNow
        };

    private static HttpResponseMessage JsonResponse(string json) =>
        new(HttpStatusCode.OK)
        {
            Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
        };

    private static Dictionary<string, string> ParseForm(string value) =>
        value.Split('&')
            .Select(part => part.Split('=', 2))
            .ToDictionary(
                part => Uri.UnescapeDataString(part[0]),
                part => Uri.UnescapeDataString(part[1].Replace("+", " ", StringComparison.Ordinal)));

    private sealed record CapturedRequest(string Uri, string? Authorization, string Body);

    private sealed class CapturingHandler(
        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }
}
