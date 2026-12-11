using JellyTune.Shared.Enums;

namespace JellyTune.Shared.Models.WebSocket;

public class PlayStateMessage
{
    public long SeekPositionTicks  { get; set; }
    public List<Guid> ItemIds { get; set; } = [];
    public PlayStateCommand Command { get; set; }
}