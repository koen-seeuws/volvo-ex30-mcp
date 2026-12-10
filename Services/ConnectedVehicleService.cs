namespace Volvo.EX30.MCP.Services;

internal class ConnectedVehicleService
{
    private readonly HttpClient _httpClient;

    public ConnectedVehicleService(IHttpClientFactory httpClientFactory)
    {
        _httpClient = httpClientFactory.CreateClient(VolvoApi.ConnectedVehicle);
    }
}