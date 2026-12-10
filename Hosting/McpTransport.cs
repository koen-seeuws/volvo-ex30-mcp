using Microsoft.Extensions.Configuration;

namespace Volvo.EX30.MCP.Hosting;

/// <summary>How MCP clients reach the server.</summary>
internal enum McpTransport
{
    /// <summary>The client starts the server and talks to it over stdin/stdout. One user, configured with <c>VOLVO_*</c> settings.</summary>
    Stdio,

    /// <summary>The server listens for Streamable HTTP; every user signs in with their own Volvo ID.</summary>
    Http,
}

internal static class McpTransportSelector
{
    /// <summary>
    /// Reads the transport from <c>--transport</c>, <c>Volvo__Transport</c> or <c>VOLVO_TRANSPORT</c>; stdio when none is set.
    /// </summary>
    public static McpTransport Select(string[] args)
    {
        var configuration = new ConfigurationBuilder()
            .AddEnvironmentVariables()
            .AddCommandLine(args)
            .Build();

        var value = configuration["transport"] ?? configuration["Volvo:Transport"] ?? configuration["VOLVO_TRANSPORT"];
        if (string.IsNullOrWhiteSpace(value))
            return McpTransport.Stdio;

        return Enum.TryParse<McpTransport>(value.Trim(), ignoreCase: true, out var transport) && Enum.IsDefined(transport)
            ? transport
            : throw new InvalidOperationException($"Unknown transport '{value}'. Use 'stdio' or 'http'.");
    }
}
