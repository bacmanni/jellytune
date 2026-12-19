using JellyTune.Gnome.Views;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using JellyTune.Shared.Services;
using Tmds.DBus;

namespace JellyTune.Gnome.DBus.MediaPlayer;

/// <summary>
/// This will control media player widget in menu
/// </summary>
public sealed class MediaPlayerService : IDisposable
{
    private readonly Connection _connection;
    private readonly IFileService _fileService;
    private readonly IPlayerService _playerService;
    private readonly ApplicationInfo _applicationInfo;
    private readonly MainWindow _mainWindow;
    private readonly string _serviceName;
    private MediaPlayer? _mediaPlayer;
    private RegisterState _registerState = RegisterState.Unregistered;

    public MediaPlayerService(Connection connection, MainWindow mainWindow, IFileService fileService, IPlayerService playerService, ApplicationInfo applicationInfo)
    {
        _connection = connection;
        _fileService = fileService;
        _playerService = playerService;
        _applicationInfo = applicationInfo;
        _mainWindow = mainWindow;
        _serviceName = $"org.mpris.MediaPlayer2.{_applicationInfo.Id}";

        _playerService.OnPlayerStateChanged += PlayerServiceOnPlayerStateChanged;
        
        _mediaPlayer = new MediaPlayer(_mainWindow, _fileService, _playerService, _applicationInfo);
    }

    private void PlayerServiceOnPlayerStateChanged(object? sender, PlayerStateArgs e)
    {
        if (e.State is PlayerState.Playing)
            _ = RegisterPlayer();
        
        if (e.State == PlayerState.None)
            if (!_playerService.HasNextTrack())
                _ = UnRegisterPlayer();

        if (e.SelectedTrack != null && _registerState == RegisterState.Registered)
            _mediaPlayer?.UpdateMetadata();
    }
    
    private async Task RegisterPlayer()
    {
        if (_mediaPlayer == null || _registerState is RegisterState.Registering or RegisterState.Registered or RegisterState.Unregistering)
            return;
        
        _registerState = RegisterState.Registering;
        await _connection.RegisterObjectAsync(_mediaPlayer);
        var dbus = _connection.CreateProxy<IFreedesktopDbus>("org.freedesktop.DBus", "/org/freedesktop/DBus");
        await dbus.RequestNameAsync(_serviceName, 0);
        _mediaPlayer.UpdateMetadata();
        _registerState = RegisterState.Registered;
    }

    private async Task UnRegisterPlayer()
    {
        if (_mediaPlayer == null || _registerState is RegisterState.Unregistered or RegisterState.Unregistering)
            return;
        
        _registerState = RegisterState.Unregistering;
        var dbus = _connection.CreateProxy<IFreedesktopDbus>("org.freedesktop.DBus", "/org/freedesktop/DBus");
        await dbus.ReleaseNameAsync(_serviceName);
        _connection.UnregisterObject(_mediaPlayer);
        _registerState = RegisterState.Unregistered;
    }
    
    public void Dispose()
    {
        _playerService.OnPlayerStateChanged -= PlayerServiceOnPlayerStateChanged;
    }
}