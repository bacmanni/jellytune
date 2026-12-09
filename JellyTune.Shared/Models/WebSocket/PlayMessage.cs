using JellyTune.Shared.Enums;

namespace JellyTune.Shared.Models.WebSocket;

public class PlayMessage
{
    public long StartPositionTicks  { get; set; }
    public List<Guid> ItemIds { get; set; } = [];
    public PlayCommand PlayCommand { get; set; }
}
