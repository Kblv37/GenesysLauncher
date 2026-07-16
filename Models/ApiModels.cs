using System.Text.Json.Serialization;

namespace GenesysLauncher.Avalonia.Models;

public sealed class ServiceInfoResponse
{
    [JsonPropertyName("service")]
    public string? Service { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("version")]
    public string? Version { get; set; }
}

public sealed class ServerStatusResponse
{
    [JsonPropertyName("serverStatus")]
    public string? ServerStatus { get; set; }

    [JsonPropertyName("timestamp")]
    public string? Timestamp { get; set; }

    [JsonPropertyName("statistics")]
    public StatusStatistics? Statistics { get; set; }

    [JsonPropertyName("rms")]
    public List<RmInfo>? Rms { get; set; }
}

public sealed class StatusStatistics
{
    [JsonPropertyName("total")]
    public int Total { get; set; }

    [JsonPropertyName("free")]
    public int Free { get; set; }

    [JsonPropertyName("busy")]
    public int Busy { get; set; }

    [JsonPropertyName("pending")]
    public int Pending { get; set; }

    [JsonPropertyName("disabled")]
    public int Disabled { get; set; }
}

public sealed class RmInfo
{
    [JsonPropertyName("number")]
    public string? Number { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("computerName")]
    public string? ComputerName { get; set; }

    [JsonPropertyName("userFullName")]
    public string? UserFullName { get; set; }

    [JsonPropertyName("lastHeartbeat")]
    public string? LastHeartbeat { get; set; }

    [JsonPropertyName("disableReason")]
    public string? DisableReason { get; set; }

    [JsonPropertyName("pendingSeconds")]
    public int PendingSeconds { get; set; }

    [JsonPropertyName("disablePending")]
    public bool DisablePending { get; set; }
}

public sealed class AllocateRequest
{
    [JsonPropertyName("computerName")]
    public string ComputerName { get; set; } = string.Empty;

    [JsonPropertyName("userFullName")]
    public string UserFullName { get; set; } = string.Empty;
}

public sealed class AllocateResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("assignedRm")]
    public string? AssignedRm { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

public sealed class HeartbeatRequest
{
    [JsonPropertyName("computerName")]
    public string ComputerName { get; set; } = string.Empty;

    [JsonPropertyName("userFullName")]
    public string UserFullName { get; set; } = string.Empty;

    [JsonPropertyName("rm")]
    public string Rm { get; set; } = string.Empty;
}

public sealed class HeartbeatResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("rm")]
    public string? Rm { get; set; }

    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [JsonPropertyName("disablePending")]
    public bool DisablePending { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}

public sealed class ManualChangeRequest
{
    [JsonPropertyName("computerName")]
    public string ComputerName { get; set; } = string.Empty;

    [JsonPropertyName("userFullName")]
    public string UserFullName { get; set; } = string.Empty;

    [JsonPropertyName("oldRm")]
    public string OldRm { get; set; } = string.Empty;

    [JsonPropertyName("newRm")]
    public string NewRm { get; set; } = string.Empty;
}

public sealed class ReleaseRequest
{
    [JsonPropertyName("computerName")]
    public string ComputerName { get; set; } = string.Empty;

    [JsonPropertyName("userFullName")]
    public string UserFullName { get; set; } = string.Empty;

    [JsonPropertyName("rm")]
    public string Rm { get; set; } = string.Empty;
}

public sealed class PendingRequest
{
    [JsonPropertyName("computerName")]
    public string ComputerName { get; set; } = string.Empty;

    [JsonPropertyName("userFullName")]
    public string UserFullName { get; set; } = string.Empty;

    [JsonPropertyName("rm")]
    public string Rm { get; set; } = string.Empty;

    [JsonPropertyName("reason")]
    public string Reason { get; set; } = string.Empty;
}

public sealed class ReclaimRequest
{
    [JsonPropertyName("computerName")]
    public string ComputerName { get; set; } = string.Empty;

    [JsonPropertyName("userFullName")]
    public string UserFullName { get; set; } = string.Empty;

    [JsonPropertyName("rm")]
    public string Rm { get; set; } = string.Empty;
}

public sealed class ReclaimResponse
{
    [JsonPropertyName("success")]
    public bool Success { get; set; }

    [JsonPropertyName("assignedRm")]
    public string? AssignedRm { get; set; }

    [JsonPropertyName("message")]
    public string? Message { get; set; }
}
