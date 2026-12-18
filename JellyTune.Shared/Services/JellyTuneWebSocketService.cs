using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using JellyTune.Shared.Models.WebSocket;
using GeneralCommand = JellyTune.Shared.Enums.GeneralCommand;
using PlayMessage = JellyTune.Shared.Models.WebSocket.PlayMessage;
using WebSocketMessageType = System.Net.WebSockets.WebSocketMessageType;

namespace JellyTune.Shared.Services;

public sealed class JellyTuneWebSocketService : IJellyTuneWebSocketService, IAsyncDisposable
{
    private IConfigurationService _configurationService;
    private IJellyTuneApiService _jellyTuneApiService;
    private IPlayerService _playerService;
    private ApplicationInfo _applicationInfo;
    private System.Timers.Timer? _updateTimer;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new JsonStringEnumConverter(),
            new GuidConverter()
        }
    };
    
    private ClientWebSocket? _socket;
    private CancellationTokenSource? _playPauseCts;
    private CancellationTokenSource? _connectCts;
    private CancellationTokenSource? _keepAliveCts;
    
    public bool IsConnected => _socket?.State == WebSocketState.Open;

    public JellyTuneWebSocketService(IConfigurationService configurationService, IJellyTuneApiService jellyTuneApiService, IPlayerService playerService, ApplicationInfo applicationInfo)
    {
        _jellyTuneApiService = jellyTuneApiService;
        _configurationService = configurationService;
        _playerService = playerService;
        _applicationInfo = applicationInfo;
    }

    public event EventHandler<WebSocketEventArgs>? OnActionReceived;

    /// <summary>
    /// Connect to websocket
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <exception cref="InvalidOperationException"></exception>
    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (IsConnected)
            return;

        Console.WriteLine($"Connecting to websocket");
        _connectCts?.Cancel();
        _connectCts?.Dispose();
        _connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

        var serverUrl = _configurationService.Get().ServerUrl;
        var accessToken = _jellyTuneApiService.GetAccessToken();
        
        var baseUri = new Uri(serverUrl.TrimEnd('/') + "/");
        var socketUri = new Uri(baseUri, "socket");

        var builder = new UriBuilder(socketUri)
        {
            Scheme = socketUri.Scheme switch
            {
                "https" => "wss",
                "http" => "ws",
                _ => throw new InvalidOperationException(
                    $"Unsupported server scheme: {socketUri.Scheme}")
            },
            Query = $"ApiKey={accessToken}"
        };

        _socket = new ClientWebSocket();
        try
        {
            await _socket.ConnectAsync(builder.Uri, _connectCts.Token);
            await _jellyTuneApiService.RegisterMediaControlAsync();
            _playerService.SetWebSocketStatus(true);
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            throw;
        }
        
        // Start receiving messages in the background.
        _ = ReceiveLoopAsync(_connectCts.Token);
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];

        try
        {
            while (!cancellationToken.IsCancellationRequested && _socket?.State == WebSocketState.Open)
            {
                using var messageStream = new MemoryStream();

                WebSocketReceiveResult result;

                do
                {
                    result = await _socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);

                    if (result.MessageType == WebSocketMessageType.Close)
                        return;

                    if (result.MessageType == WebSocketMessageType.Text)
                    {
                        messageStream.Write(buffer, 0, result.Count);
                    }

                } while (!result.EndOfMessage);

                if (result.MessageType != WebSocketMessageType.Text)
                    continue;

                var json = Encoding.UTF8.GetString(messageStream.GetBuffer(), 0, (int)messageStream.Length);

                using var document = JsonDocument.Parse(json);
                ParseJsonDocument(document);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when disconnecting.
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex);
        }
    }

    private void ParseJsonDocument(JsonDocument document)
    {
        var rootDocument = document.RootElement.Clone();
        if (!rootDocument.TryGetProperty("MessageType", out var type))
            return;
        
        var typeValue = type.GetString();
        
        // Handle keepalives separately
        if (typeValue is "KeepAlive" or "ForceKeepAlive")
        {
            Console.WriteLine(typeValue == "ForceKeepAlive" ? "Force keep-alive called" : "Keep-alive called");
            _ = CallKeepAliveAsync(50);
            return;
        }
        
        rootDocument.TryGetProperty("Data", out var data);
        
        // Use this to see incoming messages
        //Console.WriteLine(document.RootElement.GetRawText());
        
        if (typeValue is "PlayPause" or "Play" or "Pause")
        {
            var playback = data.Deserialize<PlayMessage>(_jsonOptions);
            _ = HandlePlayOrPauseAsync(playback);
        }
        else if (typeValue is "Playstate")
        {
            var playstate = data.Deserialize<PlayStateMessage>(_jsonOptions);
            _ = HandlePlaystateAsync(playstate);
        }
        else if (typeValue is "GeneralCommand")
        {
            var command = data.Deserialize<PlayCommandMessage>(_jsonOptions);
            _ = HandleGeneralCommand(command);
        }
    }
    
    private async Task CallKeepAliveAsync(int timeout)
    {
        if (_socket?.State != WebSocketState.Open)
            return;

        Console.WriteLine($"Keep-alive returned (timeout: {timeout})");
        
        _keepAliveCts?.Cancel();
        _keepAliveCts?.Dispose();
        
        _keepAliveCts = new CancellationTokenSource();
        
        var interval = TimeSpan.FromSeconds(timeout / 2.0);

        while (!_keepAliveCts.IsCancellationRequested)
        {
            await Task.Delay(interval, _keepAliveCts.Token);
            _ = SendKeepAliveAsync(_keepAliveCts.Token);
        }
    }

    private async Task SendKeepAliveAsync(CancellationToken cancellationToken = default)
    {
        if (_socket?.State != WebSocketState.Open)
            return;

        var message = JsonSerializer.Serialize(new
        {
            MessageType = "KeepAlive"
        });

        var bytes = Encoding.UTF8.GetBytes(message);
        await _socket.SendAsync(bytes, WebSocketMessageType.Text, true, cancellationToken);
    }

    private async Task HandlePlaystateAsync(PlayStateMessage? playstate)
    {
        if (playstate == null) return;

        switch (playstate.Command)
        {
            case PlayStateCommand.Pause:
                PausePlayingAsync();
                break;
            case PlayStateCommand.NextTrack:
                await NextTrackAsync();
                break;
            case PlayStateCommand.PreviousTrack:
                await PreviousTrackAsync();
                break;
            case PlayStateCommand.PlayPause:
                await PlayOrPauseAsync();
                break;
            case PlayStateCommand.Seek:
                Seek(TimeSpan.FromTicks(playstate.SeekPositionTicks));
                break;
            case PlayStateCommand.Stop:
                StopPlaying();
                break;
            case PlayStateCommand.Unpause:
                await UnPausePlayingAsync();
                break;
            case PlayStateCommand.Rewind:
                Seek(TimeSpan.FromSeconds(-30));
                break;
            case PlayStateCommand.FastForward:
                Seek(TimeSpan.FromSeconds(30));
                break;
        }
    }

    private async Task HandleGeneralCommand(PlayCommandMessage? command)
    {
        switch (command?.Name)
        {
            case GeneralCommand.Mute:
                _playerService.SetMuted(true);
                break;
            case GeneralCommand.Unmute:
                _playerService.SetMuted(false);
                break;
            case GeneralCommand.ToggleMute:
                _playerService.SetMuted(!_playerService.IsMuted());
                break;
            case GeneralCommand.VolumeDown:
                _playerService.DecreaseVolumePercent();
                break;
            case GeneralCommand.VolumeUp:
                _playerService.IncreaseVolumePercent();
                break;
            case GeneralCommand.SetVolume:
                command.Arguments.TryGetValue("Volume", out var volume);
                int.TryParse(volume?.ToString(), out var volumeInt);
                _playerService.SetVolumePercent(volumeInt);
                break;
            case GeneralCommand.SetShuffleQueue:
                command.Arguments.TryGetValue("ShuffleMode", out var mode);
                _playerService.SetShuffleMode(mode?.ToString() == "Shuffle");
                break;
        }
    }
    
    private async Task<bool> IsValidCollectionAsync(List<Guid> playbackItemIds)
    {
        var validCollection = await _jellyTuneApiService.IsInActiveCollectionAsync(playbackItemIds.FirstOrDefault());
        if (!validCollection)
        {
            OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Not in active collection" });
            return false;
        }
        
        return true;
    }

    private void StopPlaying()
    {
        OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Stopping playing" });
        _playerService.StopTrack();
    }
    
    private void Seek(TimeSpan time)
    {
        OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Seeking" });
        _playerService.SeekTrack(time.TotalSeconds);
    }
    
    private async Task PlayOrPauseAsync()
    {
        if (_playerService.IsPlaying())
        {
            _playerService.PauseTrack();
        }
        else
        {
            await _playerService.StartTrackAsync();
        }
    }
    
    private async Task StartPlayingAsync()
    {
        OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Start playing" });
        await _playerService.StartTrackAsync();
    }
    
    private async Task UnPausePlayingAsync()
    {
        OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Pause playing" });
        if (_playerService.IsPaused())
        {
            _playerService.ResumeTrackAsync();
        }
    }
    
    private void PausePlayingAsync()
    {
        OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Pause playing" });
        if (_playerService.IsPlaying())
        {
            _playerService.PauseTrack();
            _playerService.UpdatePlayStateAsync();
        }
    }
    
    private async Task NextTrackAsync()
    {
        OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Next track" });
        if (_playerService.HasNextTrack())
        {
            await _playerService.NextTrackAsync();
            _ = _playerService.UpdatePlayStateAsync();
        }
    } 
    
    private async Task PreviousTrackAsync()
    {
        OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Previous track" });
        if (_playerService.HasPreviousTrack())
        {
            await _playerService.PreviousTrackAsync();
            _ = _playerService.UpdatePlayStateAsync();
        }
    }
    
    private async Task AppendToQueueAsync(List<Guid> trackIds)
    {
        OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Appending track(s)" });
        await _playerService.AppendTracksAsync(trackIds);
        _ = _playerService.UpdatePlayStateAsync();
    }
    
    private async Task InsertToQueueAsync(List<Guid> trackIds)
    {
        OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Inserting track(s)" });
        await _playerService.InsertTracksAsync(trackIds);
        _ = _playerService.UpdatePlayStateAsync();
    }
    
    private async Task HandlePlayOrPauseAsync(PlayMessage? playback)
    {
        if (playback == null) return;
        
        _playPauseCts?.Cancel();
        _playPauseCts?.Dispose();
        _playPauseCts = new CancellationTokenSource();
        var token = _playPauseCts.Token;
        
        if (playback.PlayCommand == PlayCommand.PlayNow)
        {
            if (playback.ItemIds.Count == 0)
            {
                if (_playerService.IsPlaying())
                {
                    PausePlayingAsync();
                }
                else
                {
                    _ = StartPlayingAsync();
                }
            }
            else
            {
                var isValid = await IsValidCollectionAsync(playback.ItemIds);
                if (!isValid) return;
                
                OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Start playing" });
                await _playerService.AddTracks(playback.ItemIds, Guid.Empty, token);
                _playerService.SelectTrack();
                _ = _playerService.StartTrackAsync();
            }
        }
        else if (playback.PlayCommand == PlayCommand.PlayLast)
        {
            _ = AppendToQueueAsync(playback.ItemIds);
        }
        else if (playback.PlayCommand == PlayCommand.PlayNext)
        {
            _ = InsertToQueueAsync(playback.ItemIds);
        }
        else if (playback.PlayCommand == PlayCommand.PlayShuffle)
        {
            var isValid = await IsValidCollectionAsync(playback.ItemIds);
            if (!isValid) return;
            
            OnActionReceived?.Invoke(this, new WebSocketEventArgs() { Message = "Start playing" });
            await _playerService.AddTracks(playback.ItemIds, Guid.Empty, token);
            _playerService.ShuffleTracks();
            _playerService.SelectTrack();
            _ = _playerService.StartTrackAsync();
        }
    }
    
    /// <summary>
    /// Disconnect from websocket
    /// </summary>
    public async Task DisconnectAsync()
    {
        if (_connectCts is null)
            return;

        Console.WriteLine($"Disconnecting from websocket");
        await _connectCts.CancelAsync();

        if (_socket?.State == WebSocketState.Open)
        {
            try
            {
                await _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, $"{_applicationInfo.Name} disconnecting",
                    CancellationToken.None);
            }
            catch
            {
                Console.WriteLine("Failed to disconnect");
            }
            finally
            {
                await _jellyTuneApiService.UnRegisterMediaControlAsync();
            }
        }

        _socket?.Dispose();
        _socket = null;

        _connectCts.Dispose();
        _connectCts = null;
        _playerService.SetWebSocketStatus(false);
    }

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
    }
}