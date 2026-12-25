using JellyTune.Shared.Models;
using JellyTune.Shared.Services;

namespace JellyTune.Shared.Controls;

public sealed class QueueListController : IDisposable
{
    private readonly IPlayerService _playerService;
    private readonly IFileService _fileService;
    private readonly IFavoriteService _favoriteService;
    private readonly IConfigurationService _configurationService;
    
    public readonly List<Track> Tracks = [];
    
    public IFileService FileService => _fileService;
    public IPlayerService PlayerService => _playerService;
    public IFavoriteService FavoriteService => _favoriteService;
    public IConfigurationService ConfigurationService => _configurationService;
    
    public event EventHandler<QueueArgs>? OnQueueUpdated;
    
    public QueueListController(IPlayerService playerService, IFileService fileService, IFavoriteService favoriteService, IConfigurationService configurationService)
    {
        _playerService = playerService;
        _fileService = fileService;
        _favoriteService = favoriteService;
        _configurationService = configurationService;
        
        _playerService.OnTracksChanged += PlayerServiceOnTracksChanged;
    }

    private void PlayerServiceOnTracksChanged(object? sender, EventArgs e)
    {
        Update();
    }

    /// <summary>
    /// Update current queue. Data is fetched from playerservice
    /// </summary>
    public void Update()
    {
        Tracks.Clear();
        var tracks = _playerService.GetTracks();
        tracks.Reverse();
        Tracks.AddRange(tracks);
        OnQueueUpdated?.Invoke(this, new QueueArgs() { Count = tracks.Count });
    }
    
    
    public void Dispose() 
    {

    }

    /// <summary>
    /// Randomize current queue
    /// </summary>
    public void ShuffleTracks()
    {
        _playerService.ShuffleTracks();
        Update();
    }

    public void RemoveTrack(Guid trackId, int index)
    {
        _playerService.RemoveTrack(trackId, index);
        Update();
    }
}