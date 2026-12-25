using JellyTune.Shared.Models;
using JellyTune.Shared.Services;

namespace JellyTune.Shared.Controls;

public class FavoriteTracksController
{
    private readonly IJellyTuneApiService _jellyTuneApiService;
    private readonly IPlayerService _playerService;
    private readonly IFileService _fileService;
    private readonly IFavoriteService _favoriteService;
    private readonly IConfigurationService _configurationService;
    
    public IFileService FileService => _fileService;
    public IPlayerService PlayerService => _playerService;
    public IFavoriteService FavoriteService => _favoriteService;
    public IConfigurationService ConfigurationService => _configurationService;
    
    private CancellationTokenSource? _refreshFavoritesCts;
    
    public readonly List<Track> Tracks = [];
    public event EventHandler<EventArgs>? OnFavoriteTracksStateChanged;
    
    public FavoriteTracksController(IJellyTuneApiService jellyTuneApiService, IPlayerService playerService, IFileService fileService, IFavoriteService favoriteService, IConfigurationService configurationService)
    {
        _jellyTuneApiService = jellyTuneApiService;
        _playerService = playerService;
        _fileService = fileService;
        _favoriteService = favoriteService;
        _configurationService = configurationService;
    }

    public async Task Refresh()
    {
        _refreshFavoritesCts?.Cancel();
        _refreshFavoritesCts?.Dispose();
        
        _refreshFavoritesCts = new CancellationTokenSource();
        var cancellationToken = _refreshFavoritesCts.Token;
        
        //OnFavoriteTracksStateChanged?.Invoke(this, );
        
        try
        {
            var tracks = await _jellyTuneApiService.GetFavoriteTracksAsync(CancellationToken.None);
            cancellationToken.ThrowIfCancellationRequested();
            
            Tracks.Clear();
            Tracks.AddRange(tracks);
            //OnPlaylistTracksStateChanged?.Invoke(this, new PlaylistTracksStateArgs());
        }
        catch (OperationCanceledException)
        {
            // A newer OpenPlaylist call cancelled this one.
        }
    }
}