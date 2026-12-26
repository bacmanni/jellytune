using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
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
    public event EventHandler<ListUpdateArgs>? OnFavoriteTracksStateChanged;
    
    public FavoriteTracksController(IJellyTuneApiService jellyTuneApiService, IPlayerService playerService, IFileService fileService, IFavoriteService favoriteService, IConfigurationService configurationService)
    {
        _jellyTuneApiService = jellyTuneApiService;
        _playerService = playerService;
        _fileService = fileService;
        _favoriteService = favoriteService;
        _configurationService = configurationService;
        
        _playerService.OnPlayerStateChanged += PlayerServiceOnPlayerStateChanged;
    }

    private void PlayerServiceOnPlayerStateChanged(object? sender, PlayerStateArgs e)
    {
        if (e.State is PlayerState.Playing or PlayerState.Stopped or PlayerState.Paused or PlayerState.Starting)
        {
            OnFavoriteTracksStateChanged?.Invoke(this, new ListUpdateArgs {  UpdateTrackState = true, SelectedTrackId = e.SelectedTrack?.Id ?? e.SelectedTrackId });
        }
    }

    public async Task Refresh()
    {
        _refreshFavoritesCts?.Cancel();
        _refreshFavoritesCts?.Dispose();
        
        _refreshFavoritesCts = new CancellationTokenSource();
        var cancellationToken = _refreshFavoritesCts.Token;
        
        try
        {
            OnFavoriteTracksStateChanged?.Invoke(this, new ListUpdateArgs { Loading = true });
            var tracks = await _jellyTuneApiService.GetFavoriteTracksAsync(cancellationToken);
            var favoriteTracks = _playerService.GetUpdatedIndex(tracks).ToArray();
            Random.Shared.Shuffle(favoriteTracks);
            cancellationToken.ThrowIfCancellationRequested();
            
            Tracks.Clear();
            Tracks.AddRange(favoriteTracks);
            OnFavoriteTracksStateChanged?.Invoke(this, new ListUpdateArgs());
        }
        catch (OperationCanceledException)
        {
            // A newer refresh call cancelled this one.
        }
    }

    /// <summary>
    /// Shuffle tracks again
    /// </summary>
    public void Shuffle()
    {
        var tracks = Tracks.ToArray();
        Random.Shared.Shuffle(tracks);
        Tracks.Clear();
        var updated = _playerService.GetUpdatedIndex(tracks);
        Tracks.AddRange(updated);
        OnFavoriteTracksStateChanged?.Invoke(this, new ListUpdateArgs());
    }
}