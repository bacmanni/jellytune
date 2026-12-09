using JellyTune.Shared.Enums;

namespace JellyTune.Shared.Models.WebSocket;

public class WebSocketMessage<T>
{
    public T? Data { get; set; }
    public WebSocketMessageType  MessageType { get; set; }
}