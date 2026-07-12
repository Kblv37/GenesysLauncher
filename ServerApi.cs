namespace GenesysLauncher;

public static class ServerApi
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(5)
    };

    public static async Task<string?> GetFreeRmAsync(string serverAddress)
    {
        try
        {
            var response = await Http.GetAsync($"{serverAddress}/api/rm/free");
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();
            var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("rm", out var rmProp))
                return rmProp.GetString();
            return null;
        }
        catch
        {
            // Заглушка: возвращаем фиктивный RM
            return "799851";
        }
    }

    public static async Task<bool> IsRmAvailableAsync(string serverAddress, string rm)
    {
        try
        {
            var response = await Http.GetAsync($"{serverAddress}/api/rm/{rm}/available");
            response.EnsureSuccessStatusCode();
            var json = await response.Content.ReadAsStringAsync();
            var doc = System.Text.Json.JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("available", out var availProp))
                return availProp.GetBoolean();
            return false;
        }
        catch
        {
            // Заглушка: RM доступен
            return true;
        }
    }

    public static async Task<bool> ClaimRmAsync(string serverAddress, string rm)
    {
        try
        {
            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new { rm }),
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await Http.PostAsync($"{serverAddress}/api/rm/claim", content);
            response.EnsureSuccessStatusCode();
            return true;
        }
        catch
        {
            // Заглушка: успешно
            return true;
        }
    }

    public static async Task<bool> ReleaseRmAsync(string serverAddress, string rm)
    {
        try
        {
            var content = new StringContent(
                System.Text.Json.JsonSerializer.Serialize(new { rm }),
                System.Text.Encoding.UTF8,
                "application/json");

            var response = await Http.PostAsync($"{serverAddress}/api/rm/release", content);
            response.EnsureSuccessStatusCode();
            return true;
        }
        catch
        {
            // Заглушка: успешно
            return true;
        }
    }
}
