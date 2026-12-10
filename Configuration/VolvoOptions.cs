namespace Volvo.EX30.MCP.Configuration;

/// <summary>
/// Settings for calling the Volvo Cars APIs.
/// </summary>
/// <remarks>
/// Bound from the <c>Volvo</c> configuration section (e.g. <c>Volvo__ApiKey</c>), with the
/// <c>VOLVO_*</c> environment variables (e.g. <c>VOLVO_API_KEY</c>) as a convenient alternative.
/// </remarks>
public sealed class VolvoOptions
{
    public const string SectionName = "Volvo";

    public const string DefaultBaseUrl = "https://api.volvocars.com/";
    public const string DefaultTokenEndpoint = "https://auth.volvocars.com/realms/volvocars/protocol/openid-connect/token";
    public const string DefaultAuthorizationEndpoint = "https://auth.volvocars.com/realms/volvocars/protocol/openid-connect/auth";

    /// <summary>
    /// The scopes the http server asks for when a user signs in: <c>openid</c> (to identify the user),
    /// <c>email</c> (so <c>VOLVO_ALLOWED_USERS</c> can list email addresses) and every scope the tools use.
    /// </summary>
    public const string DefaultScopes =
        "openid email " +
        "conve:brake_status conve:climatization_start_stop conve:command_accessibility conve:commands " +
        "conve:diagnostics_engine_status conve:diagnostics_workshop conve:doors_status conve:engine_start_stop " +
        "conve:engine_status conve:fuel_status conve:battery_charge_level conve:honk_flash conve:lock " +
        "conve:lock_status conve:odometer_status conve:trip_statistics conve:tyre_status conve:unlock " +
        "conve:vehicle_relation conve:warnings conve:windows_status " +
        "energy:state:read " +
        "energy_device:user_id_token:readwrite energy_device:wallbox:control energy_device:wallbox:read energy_device:wallbox:write " +
        "location:read";

    /// <summary>Your application's VCC API key (<c>vcc-api-key</c> header).</summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// A Volvo ID access token. Enough on its own for a short session (e.g. a test access token
    /// from the developer portal); configure the refresh settings below for long-running use.
    /// </summary>
    public string? AccessToken { get; set; }

    /// <summary>OAuth2 client id of your published application, used to refresh access tokens.</summary>
    public string? ClientId { get; set; }

    /// <summary>OAuth2 client secret of your published application, used to refresh access tokens.</summary>
    public string? ClientSecret { get; set; }

    /// <summary>A Volvo ID refresh token, used to obtain new access tokens.</summary>
    public string? RefreshToken { get; set; }

    /// <summary>The Volvo ID token endpoint.</summary>
    public string TokenEndpoint { get; set; } = DefaultTokenEndpoint;

    /// <summary>The Volvo ID authorization endpoint, where the http server sends users to sign in.</summary>
    public string AuthorizationEndpoint { get; set; } = DefaultAuthorizationEndpoint;

    /// <summary>Space-separated scopes the http server asks for when a user signs in.</summary>
    public string Scopes { get; set; } = DefaultScopes;

    /// <summary>
    /// File in which rotated refresh tokens are kept, so the server keeps working after a restart.
    /// Defaults to <c>~/.volvo-ex30-mcp/tokens.json</c>. Set to an empty string to keep tokens in memory only.
    /// </summary>
    public string? TokenCachePath { get; set; }

    /// <summary>Base URL of the Volvo Cars APIs.</summary>
    public string BaseUrl { get; set; } = DefaultBaseUrl;

    /// <summary>VIN used by tools when no VIN is passed explicitly.</summary>
    public string? Vin { get; set; }

    /// <summary>Wallbox EVSE ID used by tools when no wallbox ID is passed explicitly.</summary>
    public string? WallboxId { get; set; }

    /// <summary>Whether access tokens can be refreshed with the configured settings.</summary>
    public bool CanRefresh =>
        !string.IsNullOrWhiteSpace(ClientId) &&
        !string.IsNullOrWhiteSpace(ClientSecret) &&
        !string.IsNullOrWhiteSpace(RefreshToken);

    /// <summary>Applies the <c>VOLVO_*</c> environment variables for any setting that is not configured yet.</summary>
    internal static void ApplyEnvironmentVariables(VolvoOptions options)
    {
        options.ApiKey ??= Env("VOLVO_API_KEY");
        options.AccessToken ??= Env("VOLVO_ACCESS_TOKEN");
        options.ClientId ??= Env("VOLVO_CLIENT_ID");
        options.ClientSecret ??= Env("VOLVO_CLIENT_SECRET");
        options.RefreshToken ??= Env("VOLVO_REFRESH_TOKEN");
        options.TokenCachePath ??= Env("VOLVO_TOKEN_CACHE_PATH");
        options.Vin ??= Env("VOLVO_VIN");
        options.WallboxId ??= Env("VOLVO_WALLBOX_ID");

        if (Env("VOLVO_TOKEN_ENDPOINT") is { } tokenEndpoint && options.TokenEndpoint == DefaultTokenEndpoint)
            options.TokenEndpoint = tokenEndpoint;
        if (Env("VOLVO_AUTHORIZATION_ENDPOINT") is { } authorizationEndpoint && options.AuthorizationEndpoint == DefaultAuthorizationEndpoint)
            options.AuthorizationEndpoint = authorizationEndpoint;
        if (Env("VOLVO_SCOPES") is { } scopes && options.Scopes == DefaultScopes)
            options.Scopes = scopes;
        if (Env("VOLVO_BASE_URL") is { } baseUrl && options.BaseUrl == DefaultBaseUrl)
            options.BaseUrl = baseUrl;

        options.TokenCachePath ??= Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".volvo-ex30-mcp", "tokens.json");
    }

    private static string? Env(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
