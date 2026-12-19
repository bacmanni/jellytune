using JellyTune.Shared.Models;

namespace JellyTune.Shared.Events;

public class RescanArgs : EventArgs
{
    public RescanInfo? Info { get; set; }
}