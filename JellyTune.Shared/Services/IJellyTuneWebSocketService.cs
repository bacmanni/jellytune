using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using JellyTune.Shared.Models.WebSocket;

namespace JellyTune.Shared.Services;

public interface IJellyTuneWebSocketService
{
    public event EventHandler<WebSocketEventArgs> OnActionReceived;
    public Task ConnectAsync(CancellationToken cancellationToken = default);
    public Task DisconnectAsync();
    public bool IsConnected { get; }
}