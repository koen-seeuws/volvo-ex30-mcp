using Microsoft.Extensions.Options;
using Volvo.EX30.MCP.Configuration;
using Volvo.EX30.MCP.Models.EnergyModels;

namespace Volvo.EX30.MCP.Services;

/// <summary>
/// Client for the <a href="https://developer.volvocars.com/apis/energy/v2/overview/">Energy API v2</a>.
/// </summary>
internal class EnergyService(IHttpClientFactory httpClientFactory, IOptions<VolvoOptions> options)
    : VolvoApiClient(httpClientFactory, VolvoApi.Energy, options)
{
    /// <summary>Gets the latest energy state (battery, range, charging) of a vehicle.</summary>
    public Task<EnergyState> GetEnergyStateAsync(string? vin, CancellationToken cancellationToken = default) =>
        GetAsync<EnergyState>($"vehicles/{Segment(ResolveVin(vin))}/state", cancellationToken);

    /// <summary>Gets which energy endpoints and data points the vehicle supports.</summary>
    public Task<EnergyCapabilities> GetCapabilitiesAsync(string? vin, CancellationToken cancellationToken = default) =>
        GetAsync<EnergyCapabilities>($"vehicles/{Segment(ResolveVin(vin))}/capabilities", cancellationToken);

    /// <summary>Gets the vehicle's Volvo On Call subscription status.</summary>
    public Task<VocSubscriptionResponse> GetVocSubscriptionAsync(string? vin, CancellationToken cancellationToken = default) =>
        GetAsync<VocSubscriptionResponse>($"vehicles/{Segment(ResolveVin(vin))}/voc-subscription", cancellationToken);
}
