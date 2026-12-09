namespace JellyTune.Shared.Models.WebSocket;

public class GeneralCommand
{
    public string? Name  { get; set; }
    public Dictionary<string, object?>? Arguments { get; set; }
}