using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Volvo.EX30.MCP.Authentication;

namespace Volvo.EX30.MCP.Hosting;

/// <summary>The hosted server: MCP over Streamable HTTP at <c>/mcp</c>.</summary>
internal static class HttpServer
{
    public const string McpPath = "/mcp";

    /// <summary>Creates the builder with every service registered; tests adjust it before building.</summary>
    public static WebApplicationBuilder CreateBuilder(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        builder.Services.AddVolvoApis(builder.Configuration);
        builder.Services.AddSingleton<IVolvoTokenSource, ConfiguredVolvoTokenSource>();
        builder.Services.AddSingleton<IVolvoUserContext, ConfiguredVolvoUserContext>();

        // Stateless: every request stands alone, so the signed-in user is known on each one and
        // the server keeps no session state between requests.
        builder.Services
            .AddMcpServer()
            .WithHttpTransport(options => options.Stateless = true)
            .WithToolsFromAssembly();

        return builder;
    }

    /// <summary>Builds the app and maps its endpoints.</summary>
    public static WebApplication Build(WebApplicationBuilder builder)
    {
        var app = builder.Build();

        app.MapGet("/healthz", () => Results.Text("ok"));
        app.MapMcp(McpPath);

        return app;
    }
}
