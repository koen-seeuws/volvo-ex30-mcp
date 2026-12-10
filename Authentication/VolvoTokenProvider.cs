using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volvo.EX30.MCP.Configuration;

namespace Volvo.EX30.MCP.Authentication;

/// <summary>
/// Provides Volvo ID access tokens: the configured access token, refreshed with the
/// configured client credentials and refresh token when it expires.
/// </summary>
/// <remarks>
/// Volvo ID rotates refresh tokens: each refresh returns a new refresh token and invalidates the old one.
/// The latest refresh token is therefore kept in <see cref="VolvoOptions.TokenCachePath"/>, so a restart
/// does not fall back to a configured refresh token that is no longer valid.
/// </remarks>
internal sealed class VolvoTokenProvider
{
    private static readonly TimeSpan ExpiryMargin = TimeSpan.FromSeconds(60);

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly VolvoOptions _options;
    private readonly ILogger<VolvoTokenProvider> _logger;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _lock = new(1, 1);

    private string? _accessToken;
    private DateTimeOffset _expiresAt = DateTimeOffset.MaxValue;
    private string? _refreshToken;
    private bool _cacheLoaded;

    public VolvoTokenProvider(
        IHttpClientFactory httpClientFactory,
        IOptions<VolvoOptions> options,
        ILogger<VolvoTokenProvider> logger,
        TimeProvider? timeProvider = null)
    {
        _httpClientFactory = httpClientFactory;
        _options = options.Value;
        _logger = logger;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _accessToken = string.IsNullOrWhiteSpace(_options.AccessToken) ? null : _options.AccessToken;
        _refreshToken = _options.RefreshToken;

        // A configured access token without refresh settings is used as-is; one with refresh
        // settings is used until the API rejects it, after which it is refreshed.
    }

    /// <summary>Whether a rejected access token can be replaced by refreshing it.</summary>
    public bool CanRefresh => _options.CanRefresh;

    /// <summary>Returns a valid access token, refreshing it first when it has expired.</summary>
    public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
    {
        if (_accessToken is not null && !IsExpired())
            return _accessToken;

        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_accessToken is not null && !IsExpired())
                return _accessToken;

            if (!CanRefresh)
            {
                throw new VolvoAuthenticationException(_accessToken is null
                    ? "No Volvo access token is configured. Set VOLVO_ACCESS_TOKEN, or VOLVO_CLIENT_ID, VOLVO_CLIENT_SECRET and VOLVO_REFRESH_TOKEN."
                    : "The Volvo access token has expired and cannot be refreshed. Set VOLVO_CLIENT_ID, VOLVO_CLIENT_SECRET and VOLVO_REFRESH_TOKEN, or provide a new VOLVO_ACCESS_TOKEN.");
            }

            await RefreshAsync(cancellationToken).ConfigureAwait(false);
            return _accessToken!;
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// Marks <paramref name="rejectedToken"/> as no longer valid, so the next call to
    /// <see cref="GetAccessTokenAsync"/> refreshes it.
    /// </summary>
    public void Invalidate(string rejectedToken)
    {
        if (!CanRefresh)
            return;

        _lock.Wait();
        try
        {
            if (_accessToken == rejectedToken)
                _accessToken = null;
        }
        finally
        {
            _lock.Release();
        }
    }

    private bool IsExpired() => _timeProvider.GetUtcNow() >= _expiresAt - ExpiryMargin;

    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        LoadCachedRefreshToken();

        using var request = new HttpRequestMessage(HttpMethod.Post, _options.TokenEndpoint);
        var credentials = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{_options.ClientId}:{_options.ClientSecret}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", credentials);
        request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = _refreshToken!,
        });

        var client = _httpClientFactory.CreateClient(VolvoApi.Authentication);
        using var response = await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (!response.IsSuccessStatusCode)
        {
            _logger.LogError("Refreshing the Volvo access token failed with {StatusCode}: {Body}", (int)response.StatusCode, body);
            throw new VolvoAuthenticationException(
                $"Refreshing the Volvo access token failed ({(int)response.StatusCode} {response.ReasonPhrase}). " +
                "The refresh token may have expired: sign in again and update VOLVO_REFRESH_TOKEN.");
        }

        var token = JsonSerializer.Deserialize<TokenResponse>(body)
            ?? throw new VolvoAuthenticationException("The Volvo ID token endpoint returned an empty response.");

        _accessToken = token.AccessToken;
        _expiresAt = token.ExpiresIn is > 0
            ? _timeProvider.GetUtcNow().AddSeconds(token.ExpiresIn.Value)
            : DateTimeOffset.MaxValue;

        if (!string.IsNullOrEmpty(token.RefreshToken) && token.RefreshToken != _refreshToken)
        {
            _refreshToken = token.RefreshToken;
            SaveCachedRefreshToken();
        }

        _logger.LogInformation("Refreshed the Volvo access token; it expires at {ExpiresAt:O}.", _expiresAt);
    }

    private void LoadCachedRefreshToken()
    {
        if (_cacheLoaded)
            return;
        _cacheLoaded = true;

        if (string.IsNullOrEmpty(_options.TokenCachePath) || !File.Exists(_options.TokenCachePath))
            return;

        try
        {
            var cache = JsonSerializer.Deserialize<TokenCache>(File.ReadAllText(_options.TokenCachePath));

            // Only use the cached token when it descends from the configured one: a newly configured
            // refresh token (e.g. after signing in again) always wins over an older cached one.
            if (cache?.SeedHash == Hash(_options.RefreshToken!) && !string.IsNullOrEmpty(cache.RefreshToken))
                _refreshToken = cache.RefreshToken;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not read the token cache at {Path}.", _options.TokenCachePath);
        }
    }

    private void SaveCachedRefreshToken()
    {
        if (string.IsNullOrEmpty(_options.TokenCachePath))
            return;

        try
        {
            var directory = Path.GetDirectoryName(_options.TokenCachePath);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);

            var json = JsonSerializer.Serialize(new TokenCache(Hash(_options.RefreshToken!), _refreshToken!));
            File.WriteAllText(_options.TokenCachePath, json);

            if (!OperatingSystem.IsWindows())
                File.SetUnixFileMode(_options.TokenCachePath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not write the token cache at {Path}; the rotated refresh token is kept in memory only.", _options.TokenCachePath);
        }
    }

    private static string Hash(string value) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));

    private sealed record TokenResponse(
        [property: JsonPropertyName("access_token")] string AccessToken,
        [property: JsonPropertyName("refresh_token")] string? RefreshToken,
        [property: JsonPropertyName("expires_in")] int? ExpiresIn);

    private sealed record TokenCache(string SeedHash, string RefreshToken);
}
