using System.Net.Http;
using System.Text;
using System.Text.Json;
using GenesysLauncher.Avalonia.Models;

namespace GenesysLauncher.Avalonia.Services;

public sealed class RmServerClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _baseUrl;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public RmServerClient(string serverAddress)
    {
        _baseUrl = NormalizeAddress(serverAddress);
        _http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
    }

    public string ServerAddress => _baseUrl;

    public async Task<bool> CheckHealthAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _http.GetAsync($"{_baseUrl}/health", ct);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    public async Task<ServiceInfoResponse?> GetServiceInfoAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _http.GetAsync($"{_baseUrl}/", ct);
            if (!response.IsSuccessStatusCode) return null;
            var json = await response.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<ServiceInfoResponse>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public async Task<ServerStatusResponse?> GetStatusAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _http.GetAsync($"{_baseUrl}/status", ct);
            if (!response.IsSuccessStatusCode) return null;
            var json = await response.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<ServerStatusResponse>(json, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    public async Task<AllocateResponse?> AllocateAsync(string computerName, string userFullName, CancellationToken ct = default)
    {
        var body = new AllocateRequest { ComputerName = computerName, UserFullName = userFullName };
        return await PostJsonAsync<AllocateRequest, AllocateResponse>("/allocate", body, ct);
    }

    public async Task<HeartbeatResponse?> HeartbeatAsync(string computerName, string userFullName, string rm, CancellationToken ct = default)
    {
        var body = new HeartbeatRequest { ComputerName = computerName, UserFullName = userFullName, Rm = rm };
        return await PostJsonAsync<HeartbeatRequest, HeartbeatResponse>("/heartbeat", body, ct);
    }

    public async Task<bool> ManualChangeAsync(string computerName, string userFullName, string oldRm, string newRm, CancellationToken ct = default)
    {
        var body = new ManualChangeRequest { ComputerName = computerName, UserFullName = userFullName, OldRm = oldRm, NewRm = newRm };
        return await PostJsonAsync("/manual/change", body, ct);
    }

    public async Task<bool> ReleaseAsync(string computerName, string userFullName, string rm, CancellationToken ct = default)
    {
        var body = new ReleaseRequest { ComputerName = computerName, UserFullName = userFullName, Rm = rm };
        return await PostJsonAsync("/release", body, ct);
    }

    public async Task<bool> PendingAsync(string computerName, string userFullName, string rm, string reason, CancellationToken ct = default)
    {
        var body = new PendingRequest { ComputerName = computerName, UserFullName = userFullName, Rm = rm, Reason = reason };
        return await PostJsonAsync("/pending", body, ct);
    }

    public async Task<ReclaimResponse?> ReclaimAsync(string computerName, string userFullName, string rm, CancellationToken ct = default)
    {
        var body = new ReclaimRequest { ComputerName = computerName, UserFullName = userFullName, Rm = rm };
        return await PostJsonAsync<ReclaimRequest, ReclaimResponse>("/reclaim", body, ct);
    }

    public static RmInfo? FindFreeRm(ServerStatusResponse status)
    {
        return status.Rms?
            .FirstOrDefault(r =>
                string.Equals(r.Status, "FREE", StringComparison.OrdinalIgnoreCase));
    }

    private async Task<TResponse?> PostJsonAsync<TRequest, TResponse>(string path, TRequest body, CancellationToken ct)
        where TResponse : class
    {
        try
        {
            var json = JsonSerializer.Serialize(body, JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _http.PostAsync($"{_baseUrl}{path}", content, ct);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
                return null;

            if (!response.IsSuccessStatusCode)
                return null;

            var responseJson = await response.Content.ReadAsStringAsync(ct);
            return JsonSerializer.Deserialize<TResponse>(responseJson, JsonOptions);
        }
        catch
        {
            return null;
        }
    }

    private async Task<bool> PostJsonAsync<TRequest>(string path, TRequest body, CancellationToken ct)
    {
        try
        {
            var json = JsonSerializer.Serialize(body, JsonOptions);
            var content = new StringContent(json, Encoding.UTF8, "application/json");
            var response = await _http.PostAsync($"{_baseUrl}{path}", content, ct);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    private static string NormalizeAddress(string address)
    {
        address = address.Trim().TrimEnd('/');
        if (!address.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !address.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            address = "http://" + address;
        }
        return address;
    }

    public void Dispose()
    {
        _http.Dispose();
    }
}
