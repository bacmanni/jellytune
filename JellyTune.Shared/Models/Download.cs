using JellyTune.Shared.Enums;

namespace JellyTune.Shared.Models;

public class Download
{
    public Guid Id { get; set; }
    public DownloadType Type { get; set; }
    public string? Name { get; set; }
    
    // Filled outside of model
    public long Size { get; set; }
    public int Count { get; set; }
}