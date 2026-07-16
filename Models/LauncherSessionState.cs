namespace GenesysLauncher.Avalonia.Models;

public sealed class LauncherSessionState
{
    public string ComputerName { get; } = Environment.MachineName;

    public bool ServerAvailable { get; set; }
    public string ServerStatusText { get; set; } = "CHECKING";
    public int FreeRmCount { get; set; }
    public int TotalRmCount { get; set; }

    public string? AssignedRm { get; set; }
    public string? CurrentRm { get; set; }
    public bool HasServerAssignment { get; set; }
    public bool RmDisabled { get; set; }

    public bool GenesysIsRunning { get; set; }
    public bool GenesysWasLaunchedByUs { get; set; }
}
