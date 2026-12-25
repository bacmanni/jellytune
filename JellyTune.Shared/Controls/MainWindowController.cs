using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using JellyTune.Shared.Models.WebSocket;
using JellyTune.Shared.Services;

namespace JellyTune.Shared.Controls;

public sealed class MainWindowController : IDisposable
{
    private readonly IJellyTuneApiService _jellyTuneApiService;
    private readonly IConfigurationService _configurationService;
    private readonly IPlayerService _playerService;
    private readonly IFileService _fileService;
    private readonly IDownloadService _downloadService;
    private readonly IJellyTuneWebSocketService _jellyTuneWebSocketService;
    private readonly IFavoriteService _favoriteService;
    public readonly ApplicationInfo ApplicationInfo;

    /// <summary>
    /// Application background image
    /// </summary>
    public byte[]? Background;
    
    public IConfigurationService ConfigurationService => _configurationService;
    public IJellyTuneApiService JellyTuneApiService => _jellyTuneApiService;
    public IPlayerService PlayerService => _playerService;
    public IFileService FileService => _fileService;
    public IDownloadService DownloadService => _downloadService;
    public IJellyTuneWebSocketService JellyTuneWebSocketService => _jellyTuneWebSocketService;
    public IFavoriteService FavoriteService => _favoriteService;
    
    public event EventHandler<EventArgs>? OnApplicationBackgroundChanged;
    
    private CancellationTokenSource? _applicationBackgroundCts;

    public MainWindowController(IJellyTuneApiService jellyTuneApiService, IJellyTuneWebSocketService jellyTuneWebSocketService, IConfigurationService configurationService, IPlayerService playerService, IFileService fileService, ApplicationInfo applicationInfo, IDownloadService downloadService, IFavoriteService favoriteService)
    {
        _jellyTuneApiService = jellyTuneApiService;
        _jellyTuneWebSocketService = jellyTuneWebSocketService;
        _configurationService = configurationService;
        _playerService = playerService;
        _fileService = fileService;
        ApplicationInfo = applicationInfo;
        _downloadService = downloadService;
        _favoriteService = favoriteService;
        _playerService.OnPlayerStateChanged += PlayerServiceOnOnPlayerStateChanged;
    }

    private void PlayerServiceOnOnPlayerStateChanged(object? sender, PlayerStateArgs e)
    {
        if (e.State is PlayerState.LoadedArtwork)
        {
            _ = UpdateApplicationBackground(true);
        }
        else if (e.State == PlayerState.Stopped)
        {
            _ = UpdateApplicationBackground(false);
        }
    }

    public void Dispose()
    {
        _playerService.OnPlayerStateChanged -= PlayerServiceOnOnPlayerStateChanged;
    }

    public (int, int)? GetWindowSize()
    {
        var configuration = _configurationService.Get();

        if (configuration is { WindowWidth: not null, WindowHeight: not null })
        {
            return (configuration.WindowWidth.Value, configuration.WindowHeight.Value);
        }

        return null;
    }
    
    public void UpdateWindowSize(int width, int height)
    {
        var configuration = _configurationService.Get();
        configuration.WindowWidth = width;
        configuration.WindowHeight = height;
        _configurationService.Set(configuration);
        _configurationService.Save();
    }

    public bool HasMultipleCollections()
    {
        var configuration = _configurationService.Get();
        return !string.IsNullOrWhiteSpace(configuration.PlaylistCollectionId);
    }

    private Task UpdateApplicationBackground(bool visible)
    {
        try
        {
            if (visible && ConfigurationService.Get().ShowAlbumAsBackground)
            { 
                _applicationBackgroundCts?.CancelAsync();
                _applicationBackgroundCts?.Dispose();
        
                _applicationBackgroundCts = new CancellationTokenSource();
        
                try
                {
                    var albumId = _playerService.GetSelectedAlbum()?.Id;
                    if (albumId.HasValue)
                    {
                        Background = _playerService.GetArtwork();
                        OnApplicationBackgroundChanged?.Invoke(this, EventArgs.Empty);
                    }
                    else
                    {
                        Background = null;
                        OnApplicationBackgroundChanged?.Invoke(this, EventArgs.Empty);
                    }
                }
                catch (OperationCanceledException)
                {
                    // A newer OpenAlbum call cancelled this one.
                }
            }
            else
            {
                Background = null;
                OnApplicationBackgroundChanged?.Invoke(this, EventArgs.Empty);
            }

            return Task.CompletedTask;
        }
        catch (Exception exception)
        {
            return Task.FromException(exception);
        }
    }
}