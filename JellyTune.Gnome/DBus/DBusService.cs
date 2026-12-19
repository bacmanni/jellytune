using JellyTune.Gnome.DBus.Background;
using JellyTune.Gnome.DBus.MediaPlayer;
using JellyTune.Gnome.Views;
using JellyTune.Shared.Models;
using JellyTune.Shared.Services;
using Tmds.DBus;

namespace JellyTune.Gnome.DBus;

public class DBusService : IDisposable
{
    private MediaPlayerService? _mediaPlayerService;
    private BackgroundService? _backgroundService;
    
    private readonly Connection _connection = new(Address.Session);
    private readonly IFileService _fileService;
    private readonly IPlayerService _playerService;
    private readonly ApplicationInfo _applicationInfo;
    private readonly MainWindow _mainWindow;

    private ConnectionInfo? _connectionInfo;
    
    public BackgroundService? BackgroundService => _backgroundService;
    
    public DBusService(MainWindow mainWindow, IFileService fileService, IPlayerService playerService, ApplicationInfo applicationInfo)
    {
        _mainWindow = mainWindow;
        _fileService = fileService;
        _playerService = playerService;
        _applicationInfo = applicationInfo;
    }

    /// <summary>
    /// Start connection
    /// </summary>
    public async Task ConnectAsync()
    {
        try
        {
            Console.WriteLine("Connecting to DBus");
            _connectionInfo = await _connection.ConnectAsync();

            _mediaPlayerService = new MediaPlayerService(_connection, _mainWindow, _fileService, _playerService, _applicationInfo);
            _backgroundService = new BackgroundService(_connection, _connectionInfo.LocalName);
            //await _backgroundService.RegisterApplicationAsync();
            Console.WriteLine("DBus connected");
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            throw;
        }
    }

    public void Dispose()
    {
        _mediaPlayerService?.Dispose();
        _backgroundService?.Dispose();
        _connection.Dispose();
    }
}