using JellyTune.Shared.Enums;
using JellyTune.Shared.Models;

namespace JellyTune.Shared.Services;

public interface IJellyTuneApiService
{
    public bool SetServer(string serverUrl);
    public void SetCollectionId(Guid collectionId);
    public Guid? GetCollectionId();
    public Task<bool> CheckServerAsync(string serverUrl);
    public Task<bool> LoginAsync(string username, string password);
    public Task RequestLibraryRescanAsync();
    public Task<string?> StartPlaySessionAsync(Guid trackId, List<Track> queue);
    public Task<string?> GetPlaySessionAsync();
    public Task<List<LyricItem>> GetTrackLyricsAsync(Guid trackId);
    public Task<List<Collection>> GetCollectionsAsync(CollectionType type);
    public Task<List<Album>> GetArtistsAndAlbumsAsync();
    public Task<Album> GetAlbumAsync(Guid albumId, CancellationToken cancellationToken = default);
    public Task<List<Search>> SearchAlbumAsync(string value, CancellationToken cancellationToken = default);
    public Task<List<Search>> SearchArtistAlbumsAsync(string value, CancellationToken cancellationToken = default);
    public Task<List<Search>> SearchTrackAsync(string value, CancellationToken cancellationToken = default);
    public Task<List<Track>> GetTracksAsync(Guid albumId, CancellationToken cancellationToken = default);
    public Task<List<Download>> GetDownloadsAsync(IEnumerable<Guid> albumIds,
        CancellationToken cancellationToken = default);
    public Task<Track> GetTrackAsync(Guid trackId);
    public Task<byte[]?> GetPrimaryArtAsync(Guid albumId, int? size = 200, bool blur = false);
    public Task<Stream?> GetAudioStreamAsync(Guid trackId);
    public Task<Playlist> GetPlaylistAsync(Guid playlistId);
    public Task<List<Track>> GetPlaylistTracksAsync(Guid playlistId, CancellationToken cancellationToken = default);
    public string GetAudioStreamUrl(string sessionId, Guid trackId, int? position = null);
    public Task StopPlaybackAsync(string sessionId, Guid trackId, List<Track> queue);
    public Task<List<Playlist>> GetPlaylistsAsync(Guid collectionId);
    public Uri? GetPrimaryArtUrl(Guid id);
    public Task<List<Album>> GetArtistAlbumsAsync(Guid artistId, Guid?[]? excludeAbumIds,
        CancellationToken cancellationToken);
    public Task<Artist?> GetArtistAsync(Guid artistId);
    public Task<byte[]> DownloadTrackAsync(Guid trackId, CancellationToken cancellationToken = default);
    public Task<Guid?> GetArtistByTrackIdAsync(Guid trackId, CancellationToken cancellationToken = default);
    public string GetAccessToken();
    public Task RegisterMediaControlAsync();
    public Task UnRegisterMediaControlAsync();
    public Task<bool> IsInActiveCollectionAsync(Guid trackId);
    public Task<List<Track>> GetTracksAsync(List<Guid> trackIds, CancellationToken cancellationToken);
    public Task UpdatePlaybackProgressAsync(PlaybackInfo playback, CancellationToken cancellationToken);
    public Task LogoutAsync();
    public Task<RescanInfo> CheckLibraryRescanStatus(CancellationToken rescanCtsToken);
    public Task<bool> SetTrackAsFavoriteAsync(Guid trackId, bool favorite, CancellationToken cancellationToken);
    public Task<int> GetFavoriteCount();
    public Task<List<Track>> GetFavoriteTracksAsync(CancellationToken cancellationToken);
}