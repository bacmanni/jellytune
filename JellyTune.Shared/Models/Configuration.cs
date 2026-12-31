namespace JellyTune.Shared.Models;
public class Configuration
{
    /// <summary>
    /// Take copy of configuration
    /// </summary>
    /// <returns></returns>
    public Configuration ShallowCopy()
    {
        return (Configuration)MemberwiseClone();
    }
    
    /// <summary>
    /// Server to be used
    /// </summary>
    public string ServerUrl { get; set; } = string.Empty;

    /// <summary>
    /// Username for the server
    /// </summary>
    public string Username { get; set; } = string.Empty;
    
    /// <summary>
    /// Password for the server
    /// </summary>
    public string? Password { get; set; } = string.Empty;

    /// <summary>
    /// Selected audio collection id
    /// </summary>
    public string CollectionId { get; set; } = string.Empty;
    
    /// <summary>
    /// Selected playlist collection (Optional)
    /// </summary>
    public string? PlaylistCollectionId { get; set; } = null;

    /// <summary>
    /// Should album art be stored on disk
    /// </summary>
    public bool CacheAlbumArt { get; set; } = true;
    
    /// <summary>
    /// Should list data be cached
    /// </summary>
    public bool CacheListData { get; set; } = true;

    /// <summary>
    /// Should list separator be visible
    /// </summary>
    public bool ShowListSeparator {  get; set; } = false;
    
    /// <summary>
    /// Should album art be shown as application background
    /// </summary>
    public bool ShowAlbumAsBackground {  get; set; } = false;
    
    /// <summary>
    /// Highlight currently playing lyric if data available
    /// </summary>
    public bool ShowLyricHighlight {  get; set; } = false;

    /// <summary>
    /// Should quit only close application to the background
    /// </summary>
    public bool CloseWindowToBackground { get; set; } = false;
    
    /// <summary>
    /// Is remote control allowed
    /// </summary>
    public bool AllowRemoteControl { get; set; } = false;
    
    /// <summary>
    /// How many retries request tries if failed
    /// </summary>
    public int RetryCount {  get; set; } = 3;

    /// <summary>
    /// Device id. This specifies the current device. Is generated at startup, if not found
    /// </summary>
    public string? DeviceId { get; set; }
    
    /// <summary>
    /// Application window width
    /// </summary>
    public int? WindowWidth {  get; set; }
    
    /// <summary>
    /// Application window height
    /// </summary>
    public int? WindowHeight { get; set; }

    /// <summary>
    /// Show favorites on album tracks
    /// </summary>
    public bool ShowFavoriteOnTrack { get; set; } = false;
    
    /// <summary>
    /// Show favorites related playlists
    /// </summary>
    public bool ShowFavoriteOnPlaylist { get; set; } = false;
    
    /// <summary>
    /// Show mix of favorites on playlists
    /// </summary>
    public bool ShowMixOfFavorites { get; set; }

    /// <summary>
    /// Seek bar: 0=Hidden, 1=Icon, 2=Always visible
    /// </summary>
    public int ShowSeekBar {  get; set; } = 0;
    
    #region Player
    
    /// <summary>
    /// Show button for lyrics dialog
    /// </summary>
    public bool ShowLyrics { get; set; } = true;

    /// <summary>
    /// Show button for volume control
    /// </summary>
    public bool ShowVolume {  get; set; } = false;
    
    /// <summary>
    /// Show button currently playing album
    /// </summary>
    public bool ShowCurrentAlbum {  get; set; } = false;

    #endregion
}