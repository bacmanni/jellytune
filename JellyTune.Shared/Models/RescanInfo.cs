using Jellyfin.Sdk.Generated.Models;

namespace JellyTune.Shared.Models;

public class RescanInfo
{
    public bool IsRunning { get; set; }
    public double? Progress { get; set; }
    public string? LastResult { get; set; }
}