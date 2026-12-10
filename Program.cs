using Microsoft.Extensions.Hosting;
using Volvo.EX30.MCP.Hosting;

// stdio (default): one user, configured with VOLVO_* settings.
// http: a hosted server where every user signs in with their own Volvo ID.
if (McpTransportSelector.Select(args) == McpTransport.Http)
    await HttpServer.Build(HttpServer.CreateBuilder(args)).RunAsync();
else
    await StdioServer.Build(args).RunAsync();
