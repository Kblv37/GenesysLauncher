namespace GenesysLauncher;

public sealed class LauncherSettings
{
    public string ServerAddress { get; set; } = "http://localhost:8080";
    public string? CustomGenesysFolder { get; set; }
}
