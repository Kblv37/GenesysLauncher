namespace GenesysLauncher.Avalonia.Models;

public sealed class GenesysPaths
{
    public string ExecutablePath { get; }
    public string ConfigPath { get; }
    public bool ExecutableExists { get; }
    public bool ConfigExists { get; }
    public bool IsValid => ExecutableExists && ConfigExists;

    public GenesysPaths(string executablePath, string configPath)
    {
        ExecutablePath = executablePath;
        ConfigPath = configPath;

        try { ExecutableExists = File.Exists(executablePath); }
        catch { ExecutableExists = false; }

        try { ConfigExists = File.Exists(configPath); }
        catch { ConfigExists = false; }
    }
}
