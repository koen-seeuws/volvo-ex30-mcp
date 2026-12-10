namespace Volvo.EX30.MCP.Services;

internal class LocationService
{
    private readonly HttpClient _httpClient;
    
    public LocationService(IHttpClientFactory httpClientFactory)
    {
        _httpClient = httpClientFactory.CreateClient(VolvoApi.Location);
    }
}