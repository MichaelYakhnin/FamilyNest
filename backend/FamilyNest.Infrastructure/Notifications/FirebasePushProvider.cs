using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FamilyNest.Domain.Entities;
using Microsoft.Extensions.Options;

namespace FamilyNest.Infrastructure.Notifications;

public sealed class FirebasePushProvider(
    HttpClient httpClient,
    FcmAccessTokenProvider accessTokenProvider,
    IOptions<PushNotificationOptions> options) : IPushNotificationProvider
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly FirebasePushOptions _options = options.Value.Fcm;

    public DevicePlatform Platform => DevicePlatform.Android;

    public async Task<PushDeliveryResult> SendAsync(
        NotificationDevice device,
        PendingPushNotification notification,
        CancellationToken cancellationToken)
    {
        var accessToken = await accessTokenProvider.GetAccessTokenAsync(cancellationToken);
        var data = JsonSerializer.Deserialize<Dictionary<string, string>>(notification.DataJson)
            ?? [];
        using var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://fcm.googleapis.com/v1/projects/{Uri.EscapeDataString(_options.ProjectId)}/messages:send");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer", accessToken);
        request.Content = JsonContent.Create(new
        {
            message = new
            {
                token = device.Token,
                notification = new { title = notification.Title, body = notification.Body },
                data
            }
        }, options: JsonOptions);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        if (response.IsSuccessStatusCode)
        {
            return PushDeliveryResult.Delivered;
        }

        if (await IsUnregisteredAsync(response, cancellationToken))
        {
            return PushDeliveryResult.InvalidDeviceToken;
        }

        throw new HttpRequestException(
            $"FCM returned HTTP {(int)response.StatusCode}.",
            inner: null,
            response.StatusCode);
    }

    private static async Task<bool> IsUnregisteredAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        if (response.StatusCode != HttpStatusCode.NotFound
            && response.StatusCode != HttpStatusCode.BadRequest)
        {
            return false;
        }

        await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken);
        return document.RootElement.TryGetProperty("error", out var error)
            && error.TryGetProperty("status", out var status)
            && status.GetString() == "UNREGISTERED";
    }
}
