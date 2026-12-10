namespace Volvo.EX30.MCP.Services;

internal class EnergyService
{
    private readonly HttpClient _httpClient;
    
    public EnergyService(IHttpClientFactory httpClientFactory)
    {
        _httpClient = httpClientFactory.CreateClient(VolvoApi.Energy);
    }
}