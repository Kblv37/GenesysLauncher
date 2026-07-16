namespace GenesysLauncher.Avalonia.Models;

public sealed class LauncherSettings
{
    public string ServerAddress { get; set; } = "http://localhost:8080";
    public string? CustomGenesysFolder { get; set; }
    public string UserFullName { get; set; } = string.Empty;
    public string? LastAssignedRm { get; set; }
}
