using GenesysLauncher.Avalonia.Models;

namespace GenesysLauncher.Avalonia.Services;

public static class GenesysPathResolver
{
    public static GenesysPaths Resolve(string? customFolder = null)
    {
        string basePath;

        if (!string.IsNullOrWhiteSpace(customFolder))
        {
            basePath = customFolder;
        }
        else
        {
            basePath = Path.Combine(AppContext.BaseDirectory, "Genesys SIP Phone");
        }

        string exePath = Path.Combine(basePath, "GenesysSIPPhone.exe");
        string configPath = Path.Combine(basePath, "Config", "genesys_phoneConfig.xml");

        return new GenesysPaths(exePath, configPath);
    }
}
