using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Volvo.EX30.MCP;
using Volvo.EX30.MCP.Authentication;
using Volvo.EX30.MCP.Configuration;
using Volvo.EX30.MCP.Services;

var builder = Host.CreateApplicationBuilder(args);

// Configuration: the "Volvo" section (e.g. Volvo__ApiKey), with VOLVO_* environment variables as fallback.
builder.Services
    .AddOptions<VolvoOptions>()
    .Bind(builder.Configuration.GetSection(VolvoOptions.SectionName))
    .PostConfigure(VolvoOptions.ApplyEnvironmentVariables);

// Authentication: every Volvo API needs the VCC API key and a Volvo ID access token.
builder.Services.AddSingleton<IVolvoTokenSource, ConfiguredVolvoTokenSource>();
builder.Services.AddTransient<VolvoAuthenticationHandler>();
builder.Services.AddHttpClient(VolvoApi.Authentication);

// Volvo APIs
AddVolvoApiClient(VolvoApi.ConnectedVehicle, VolvoApi.ConnectedVehiclePath);
AddVolvoApiClient(VolvoApi.EnergyDevice, VolvoApi.EnergyDevicePath);
AddVolvoApiClient(VolvoApi.Energy, VolvoApi.EnergyPath);
AddVolvoApiClient(VolvoApi.Location, VolvoApi.LocationPath);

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

void AddVolvoApiClient(string name, string relativePath) =>
    builder.Services
        .AddHttpClient(name, (services, client) =>
        {
            var baseUrl = services.GetRequiredService<IOptions<VolvoOptions>>().Value.BaseUrl;
            client.BaseAddress = new Uri(new Uri(baseUrl.TrimEnd('/') + "/"), relativePath);
            client.Timeout = TimeSpan.FromSeconds(60);
        })
        .AddHttpMessageHandler<VolvoAuthenticationHandler>();
