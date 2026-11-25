using System.IdentityModel.Tokens.Jwt;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace FamilyNest.Infrastructure.Notifications;

public sealed class FcmAccessTokenProvider(
    HttpClient httpClient,
    IOptions<PushNotificationOptions> options)
{
    private const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    private const string MessagingScope = "https://www.googleapis.com/auth/firebase.messaging";
    private static readonly TimeSpan RefreshMargin = TimeSpan.FromMinutes(2);
    private readonly FirebasePushOptions _options = options.Value.Fcm;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);
    private string? _accessToken;
    private DateTimeOffset _expiresAt;

    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
    {
        if (_accessToken is not null && _expiresAt - DateTimeOffset.UtcNow > RefreshMargin)
        {
            return _accessToken;
        }

        await _refreshLock.WaitAsync(cancellationToken);
        try
        {
            if (_accessToken is not null && _expiresAt - DateTimeOffset.UtcNow > RefreshMargin)
            {
                return _accessToken;
            }

            var now = DateTimeOffset.UtcNow;
            using var rsa = RSA.Create();
            rsa.ImportFromPem(_options.PrivateKey.Replace("\\n", "\n", StringComparison.Ordinal));
            var signingKey = new RsaSecurityKey(rsa);
            var credentials = new SigningCredentials(signingKey, SecurityAlgorithms.RsaSha256);
            var header = new JwtHeader(credentials);
            var payload = new JwtPayload
            {
                ["iss"] = _options.ClientEmail,
                ["scope"] = MessagingScope,
                ["aud"] = TokenEndpoint,
                ["iat"] = now.ToUnixTimeSeconds(),
                ["exp"] = now.AddMinutes(55).ToUnixTimeSeconds()
            };
            var assertion = new JwtSecurityToken(header, payload);
            var handler = new JwtSecurityTokenHandler();
            using var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint)
            {
                Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                    ["assertion"] = handler.WriteToken(assertion)
                })
            };
            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            await using var content = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var result = await JsonDocument.ParseAsync(content, cancellationToken: cancellationToken);
            _accessToken = result.RootElement.GetProperty("access_token").GetString()
                ?? throw new InvalidOperationException("FCM OAuth response omitted its access token.");
            var expiresIn = result.RootElement.GetProperty("expires_in").GetInt32();
            _expiresAt = DateTimeOffset.UtcNow.AddSeconds(expiresIn);
            return _accessToken;
        }
        finally
        {
            _refreshLock.Release();
        }
    }
}
