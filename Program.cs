using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Volvo.EX30.MCP;
using Volvo.EX30.MCP.Services;
using Volvo.EX30.MCP.Tools;

var builder = Host.CreateApplicationBuilder(args);

// Volvo APIs
builder.Services.AddHttpClient(VolvoApi.ConnectedVehicle);
builder.Services.AddHttpClient(VolvoApi.EnergyDevice);
builder.Services.AddHttpClient(VolvoApi.Energy);
builder.Services.AddHttpClient(VolvoApi.Location);

builder.Services.AddScoped<ConnectedVehicleService>();
builder.Services.AddScoped<EnergyDeviceService>();
builder.Services.AddScoped<EnergyService>();
builder.Services.AddScoped<LocationService>();

// Configure all logs to go to stderr (stdout is used for the MCP protocol messages).
builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

// Add the MCP services: the transport to use (stdio) and the tools to register.
builder.Services
    .AddMcpServer()
    .WithStdioServerTransport()
    .WithToolsFromAssembly();

await builder.Build().RunAsync();