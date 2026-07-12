namespace GenesysLauncher;

static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        var env = EnvLoader.Load();
        var settings = LauncherSettingsService.Load();

        ApplyEnvOverrides(settings, env);

        Application.Run(new Form1(settings));
    }

    private static void ApplyEnvOverrides(LauncherSettings settings, Dictionary<string, string> env)
    {
        bool hasHost = env.TryGetValue("SERVER_HOST", out string? host);
        bool hasPort = env.TryGetValue("SERVER_PORT", out string? port);

        if (hasHost && hasPort &&
            !string.IsNullOrWhiteSpace(host) &&
            !string.IsNullOrWhiteSpace(port))
        {
            settings.ServerAddress = $"http://{host.Trim()}:{port.Trim()}";
        }
        else if (hasHost && !string.IsNullOrWhiteSpace(host))
        {
            settings.ServerAddress = $"http://{host.Trim()}:8080";
        }

        if (env.TryGetValue("GENESYS_FOLDER", out string? folder) &&
            !string.IsNullOrWhiteSpace(folder))
        {
            string resolved = Path.GetFullPath(
                Path.Combine(AppContext.BaseDirectory, folder.Trim()));
            settings.CustomGenesysFolder = resolved;
        }
    }
}
