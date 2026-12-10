namespace Volvo.EX30.MCP.Configuration;

/// <summary>
/// Settings of the http server, where every user signs in with their own Volvo ID.
/// </summary>
/// <remarks>
/// Bound from the <c>Volvo:Server</c> configuration section (e.g. <c>Volvo__Server__PublicUrl</c>), with
/// <c>VOLVO_*</c> environment variables (e.g. <c>VOLVO_PUBLIC_URL</c>) as an alternative.
/// </remarks>
public sealed class VolvoServerOptions
{
    public const string SectionName = "Volvo:Server";

    /// <summary>
    /// The URL users and MCP clients reach the server at, such as <c>https://volvo.example.com</c>.
    /// The MCP endpoint is <c>{PublicUrl}/mcp</c>; Volvo ID redirects to <c>{PublicUrl}/oauth/volvo/callback</c>.
    /// </summary>
    public string? PublicUrl { get; set; }

    /// <summary>Folder for the database and the data protection keys. Defaults to <c>~/.volvo-ex30-mcp</c>.</summary>
    public string? DataPath { get; set; }

    /// <summary>
    /// Volvo ID users who may sign in, by user id (the <c>sub</c> claim) or email address.
    /// When empty, nobody can sign in unless <see cref="AllowAllUsers"/> is set.
    /// </summary>
    public List<string> AllowedUsers { get; set; } = [];

    /// <summary>Lets every Volvo ID user sign in. Each still only reaches their own cars.</summary>
    public bool AllowAllUsers { get; set; }

    /// <summary>Most MCP requests one user can make per minute.</summary>
    public int RequestsPerMinute { get; set; } = 60;

    /// <summary>How long an access token issued to an MCP client is valid.</summary>
    public TimeSpan AccessTokenLifetime { get; set; } = TimeSpan.FromHours(1);

    /// <summary>How long an unused refresh token issued to an MCP client is valid.</summary>
    public TimeSpan RefreshTokenLifetime { get; set; } = TimeSpan.FromDays(30);

    /// <summary>The OAuth issuer: <see cref="PublicUrl"/> without a trailing slash.</summary>
    public string Issuer => (PublicUrl ?? string.Empty).TrimEnd('/');

    /// <summary>The URL of the MCP endpoint, which is the resource MCP clients ask tokens for.</summary>
    public string ResourceUrl => Issuer + "/mcp";

    /// <summary>Where Volvo ID sends users back to after they sign in.</summary>
    public string VolvoCallbackUrl => Issuer + "/oauth/volvo/callback";

    /// <summary>Whether cookies must be marked secure.</summary>
    public bool UsesHttps => Issuer.StartsWith("https://", StringComparison.OrdinalIgnoreCase);

    /// <summary>The database file.</summary>
    public string DatabasePath => Path.Combine(DataPath!, "server.db");

    /// <summary>Applies the <c>VOLVO_*</c> environment variables for any setting that is not configured yet.</summary>
    internal static void ApplyEnvironmentVariables(VolvoServerOptions options)
    {
        options.PublicUrl ??= Env("VOLVO_PUBLIC_URL");
        options.DataPath ??= Env("VOLVO_DATA_PATH");

        if (options.AllowedUsers.Count == 0 && Env("VOLVO_ALLOWED_USERS") is { } allowed)
            options.AllowedUsers = [.. allowed.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
        if (!options.AllowAllUsers && bool.TryParse(Env("VOLVO_ALLOW_ALL_USERS"), out var allowAll))
            options.AllowAllUsers = allowAll;
        if (int.TryParse(Env("VOLVO_RATE_LIMIT_PER_MINUTE"), out var perMinute))
            options.RequestsPerMinute = perMinute;

        options.DataPath ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".volvo-ex30-mcp");
    }

    /// <summary>Checks the settings the http server cannot run without.</summary>
    internal static IEnumerable<string> Validate(VolvoServerOptions server, VolvoOptions volvo)
    {
        if (!Uri.TryCreate(server.PublicUrl, UriKind.Absolute, out var url) || url.Scheme is not ("https" or "http") ||
            !string.IsNullOrEmpty(url.Query) || !string.IsNullOrEmpty(url.Fragment))
            yield return "Set VOLVO_PUBLIC_URL to the server's public URL, such as https://volvo.example.com.";
        if (string.IsNullOrWhiteSpace(volvo.ApiKey))
            yield return "Set VOLVO_API_KEY to your application's VCC API key.";
        if (string.IsNullOrWhiteSpace(volvo.ClientId) || string.IsNullOrWhiteSpace(volvo.ClientSecret))
            yield return "Set VOLVO_CLIENT_ID and VOLVO_CLIENT_SECRET to your application's OAuth2 credentials.";
        if (!volvo.Scopes.Split(' ').Contains("openid"))
            yield return "VOLVO_SCOPES must include openid, which identifies the user who signs in.";
        if (server.RequestsPerMinute <= 0)
            yield return "VOLVO_RATE_LIMIT_PER_MINUTE must be a positive number.";
    }

    private static string? Env(string name) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
