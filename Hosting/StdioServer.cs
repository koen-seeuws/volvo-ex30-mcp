using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volvo.EX30.MCP.Authentication;

namespace Volvo.EX30.MCP.Hosting;

/// <summary>The single-user server: started by the MCP client, configured with <c>VOLVO_*</c> settings.</summary>
internal static class StdioServer
{
    public static IHost Build(string[] args)
    {
        var builder = Host.CreateApplicationBuilder(args);

        builder.Services.AddVolvoApis(builder.Configuration);
        builder.Services.AddSingleton<IVolvoTokenSource, ConfiguredVolvoTokenSource>();
        builder.Services.AddSingleton<IVolvoUserContext, ConfiguredVolvoUserContext>();

        // Configure all logs to go to stderr (stdout is used for the MCP protocol messages).
        builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

        builder.Services
            .AddMcpServer()
            .WithStdioServerTransport()
            .WithToolsFromAssembly();

        return builder.Build();
    }
}
