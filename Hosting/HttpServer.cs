using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using ModelContextProtocol.AspNetCore.Authentication;
using ModelContextProtocol.Authentication;
using Volvo.EX30.MCP.Authentication;
using Volvo.EX30.MCP.Configuration;
using Volvo.EX30.MCP.OAuth;

namespace Volvo.EX30.MCP.Hosting;

/// <summary>
/// The hosted server: MCP over Streamable HTTP at <c>/mcp</c>, where every user signs in with their own Volvo ID.
/// </summary>
internal static class HttpServer
{
    public const string McpPath = "/mcp";
    private const string McpRateLimitPolicy = "mcp";

    /// <summary>Creates the builder with every service registered; tests adjust it before building.</summary>
    public static WebApplicationBuilder CreateBuilder(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);
        var services = builder.Services;

        services.AddVolvoApis(builder.Configuration);

        // Every user signs in themselves: the single-user settings must not leak into their requests.
        services.PostConfigure<VolvoOptions>(volvo =>
        {
            volvo.AccessToken = null;
            volvo.RefreshToken = null;
            volvo.Vin = null;
            volvo.WallboxId = null;
        });

        services
            .AddOptions<VolvoServerOptions>()
            .Bind(builder.Configuration.GetSection(VolvoServerOptions.SectionName))
            .PostConfigure(VolvoServerOptions.ApplyEnvironmentVariables)
            .Validate<IOptions<VolvoOptions>>(
                (server, volvo) => !VolvoServerOptions.Validate(server, volvo.Value).Any(),
                "The http server is not fully configured.")
            .ValidateOnStart();
        services.AddSingleton<IStartupFilter, ConfigurationReport>();

        // Who is calling: the user behind the MCP access token, and their Volvo ID token.
        services.TryAddSingleton(TimeProvider.System);
        services.AddHttpContextAccessor();
        services.AddSingleton<IVolvoUserContext, HttpVolvoUserContext>();
        services.AddSingleton<ServerDatabase>();
        services.AddSingleton<OAuthStore>();
        services.AddSingleton<VolvoUserStore>();
        services.AddSingleton<UserAccessPolicy>();
        services.AddSingleton<UserVolvoTokenSource>();
        services.AddSingleton<IVolvoTokenSource>(provider => provider.GetRequiredService<UserVolvoTokenSource>());

        // Data protection encrypts the stored Volvo refresh tokens and the sign-in state; keep its keys with the database.
        services.AddDataProtection().SetApplicationName("Volvo.EX30.MCP");
        services.AddOptions<KeyManagementOptions>().Configure<IOptions<VolvoServerOptions>>((keys, server) =>
            keys.XmlRepository = new FileSystemXmlRepository(new DirectoryInfo(Path.Combine(server.Value.DataPath!, "keys")), NullLoggerFactory.Instance));

        services.AddAntiforgery(options =>
        {
            options.Cookie.Name = "volvo_mcp_antiforgery";
            options.FormFieldName = "antiforgery";
        });
        services.AddOptions<Microsoft.AspNetCore.Antiforgery.AntiforgeryOptions>().Configure<IOptions<VolvoServerOptions>>((antiforgery, server) =>
            antiforgery.Cookie.SecurePolicy = server.Value.UsesHttps
                ? Microsoft.AspNetCore.Http.CookieSecurePolicy.Always
                : Microsoft.AspNetCore.Http.CookieSecurePolicy.SameAsRequest);

        services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = McpTokenAuthenticationHandler.SchemeName;
                options.DefaultChallengeScheme = McpAuthenticationDefaults.AuthenticationScheme;
            })
            .AddScheme<AuthenticationSchemeOptions, McpTokenAuthenticationHandler>(McpTokenAuthenticationHandler.SchemeName, null)
            .AddMcp();
        services.AddOptions<McpAuthenticationOptions>(McpAuthenticationDefaults.AuthenticationScheme)
            .Configure<IOptions<VolvoServerOptions>>((mcp, server) => mcp.ResourceMetadata = new ProtectedResourceMetadata
            {
                Resource = server.Value.ResourceUrl,
                AuthorizationServers = [server.Value.Issuer],
                ScopesSupported = [OAuthEndpoints.DefaultScope],
                BearerMethodsSupported = ["header"],
                ResourceName = "Volvo EX30 MCP",
            });
        services.AddAuthorization();

        // Rate limits: MCP requests per signed-in user, sign-in requests per client address.
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(McpRateLimitPolicy, context =>
            {
                var perMinute = context.RequestServices.GetRequiredService<IOptions<VolvoServerOptions>>().Value.RequestsPerMinute;
                var user = context.User.FindFirst(McpTokenAuthenticationHandler.UserIdClaim)?.Value ?? "anonymous";
                return RateLimitPartition.GetFixedWindowLimiter(user, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = perMinute,
                    Window = TimeSpan.FromMinutes(1),
                });
            });
            options.AddPolicy(OAuthEndpoints.RateLimitPolicy, context =>
                RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 30,
                    Window = TimeSpan.FromMinutes(1),
                }));
        });

        // Stateless: every request stands alone, so the signed-in user is known on each one and
        // the server keeps no session state between requests.
        services
            .AddMcpServer()
            .WithHttpTransport(options => options.Stateless = true)
            .WithToolsFromAssembly();

        return builder;
    }

    /// <summary>Builds the app and maps its endpoints.</summary>
    public static WebApplication Build(WebApplicationBuilder builder)
    {
        var app = builder.Build();

        app.UseAuthentication();
        app.UseAuthorization();
        app.UseRateLimiter();

        app.MapGet("/healthz", () => Results.Text("ok"));
        app.MapOAuthEndpoints();
        app.MapMcp(McpPath).RequireAuthorization().RequireRateLimiting(McpRateLimitPolicy);

        return app;
    }

    /// <summary>Logs, at startup, what is missing from the configuration and who may sign in.</summary>
    private sealed class ConfigurationReport(
        IOptions<VolvoOptions> volvo, IOptionsMonitor<VolvoServerOptions> server, IConfiguration configuration,
        ILogger<ConfigurationReport> logger) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next)
        {
            var settings = server.CurrentValue;
            foreach (var problem in VolvoServerOptions.Validate(settings, volvo.Value))
                logger.LogCritical("{Problem}", problem);

            if (settings.AllowAllUsers)
                logger.LogWarning("VOLVO_ALLOW_ALL_USERS is set: every Volvo ID user can sign in and use your API key.");
            else if (settings.AllowedUsers.Count == 0)
                logger.LogWarning("No Volvo ID user is allowed to sign in. Sign in once, then add the user id shown to VOLVO_ALLOWED_USERS.");

            string[] ignored = ["VIN", "WALLBOX_ID", "ACCESS_TOKEN", "REFRESH_TOKEN"];
            foreach (var name in ignored.Where(n => !string.IsNullOrEmpty(configuration[$"VOLVO_{n}"])))
                logger.LogWarning("VOLVO_{Name} is ignored by the http server: every user signs in with their own Volvo ID.", name);

            logger.LogInformation("MCP endpoint: {ResourceUrl}. Register {CallbackUrl} as a redirect URI of your Volvo application.",
                settings.ResourceUrl, settings.VolvoCallbackUrl);
            return next;
        }
    }
}
