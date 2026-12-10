namespace Volvo.EX30.MCP.Services;

internal class EnergyDeviceService
{
    private readonly HttpClient _httpClient;
    
    public EnergyDeviceService(IHttpClientFactory httpClientFactory)
    {
        _httpClient = httpClientFactory.CreateClient(VolvoApi.EnergyDevice);
    }
}