using System.Net.Http.Json;
using AlpSoftAdminPaneli.Mobile.Models;

namespace AlpSoftAdminPaneli.Mobile.Services;

public sealed class LicenseApiClient
{
    private readonly HttpClient _httpClient;

    public LicenseApiClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<IReadOnlyList<LicenseRecordDto>> GetLicensesAsync()
    {
        var data = await _httpClient.GetFromJsonAsync<List<LicenseRecordDto>>("api/licenses");
        return data ?? new List<LicenseRecordDto>();
    }

    public async Task<SendLicenseResponse?> SendLicenseAsync(SendLicenseRequest request)
    {
        var response = await _httpClient.PostAsJsonAsync("api/licenses/send", request);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        return await response.Content.ReadFromJsonAsync<SendLicenseResponse>();
    }
}
