namespace JellyTune.Shared.Models;

public class PlaybackInfo
{
    public List<Guid> TrackIds { get; set; }
    public bool? IsMuted { get; set; }
    public bool? IsPaused { get; set; }
    public Guid? TrackId { get; set; }
    public string? PlaySessionId { get; set; }
    public long? Position { get; set; }
    public int? Volume { get; set; }
}