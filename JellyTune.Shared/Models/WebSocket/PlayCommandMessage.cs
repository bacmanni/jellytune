using JellyTune.Shared.Enums;

namespace JellyTune.Shared.Models.WebSocket;

public class PlayCommandMessage
{
    public GeneralCommand? Name  { get; set; }
    public Dictionary<string, object?> Arguments { get; set; } = [];
}