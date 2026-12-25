using Adw;
using Gdk;
using GLib;
using GObject;
using Gtk;
using JellyTune.Gnome.Enums;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Models;
using JellyTune.Shared.Services;
using Spinner = Adw.Spinner;

namespace JellyTune.Gnome.Views;

[Subclass<ActionRow>(qualifiedName: "JellyTuneTrackRow")]
[Template<AssemblyResource>("JellyTune.Gnome.Blueprints.track_row.ui")]
public partial class TrackRow
{
    private IFileService  _fileService;
    private IPlayerService _playerService;
    private IFavoriteService _favoriteService;
    private Track _track;
    private PlayerState _startupState;
    private bool _showQueue = false;

    [Connect] private Image _status;
    [Connect] private Spinner _spinner;
    [Connect] private Image _albumArt;
    [Connect] private Label _runtime;
    [Connect] private Label _number;
    [Connect] private Button _favorites;
    [Connect] private Image _favoritesImage;
    
    public Guid TrackId => _track.Id;
    public int TrackIndex => _track.Index;
    
    public static TrackRow NewWithValues(IFavoriteService favoriteService, IPlayerService playerService, IFileService fileService, Track track, PlayerState state, List<RowProperty> properties)
    {
        var obj = NewWithProperties([]);
        obj._playerService = playerService;
        obj._fileService = fileService;
        obj._favoriteService = favoriteService;
        obj._track = track;
        obj._startupState = state;
        obj._showQueue = properties.Contains(RowProperty.Queue);
        obj._favorites.SetVisible(properties.Contains(RowProperty.FavoriteEdit));
        obj.Activatable = true;
        obj.Focusable = true;
        obj.Selectable = false;
        
        obj._runtime.SetText(obj._track.RunTime.ToString("m\\:ss"));

        if (properties.Contains(RowProperty.Extended))
        {
            obj._number.SetVisible(false);
            obj._albumArt.SetVisible(true);
            
            obj.SetSubtitle(Markup.EscapeText(obj._track.Artist ?? string.Empty));
        }
        else
        {
            if (obj._track.Number > 0)
                obj._number.SetText($"{obj._track.Number.ToString()}.");
        }

        obj.InitializeController();
        return obj;
    }

    private void InitializeController()
    {
        UpdateState(_startupState);
        UpdateFavorite();
        _favorites.OnClicked += FavoritesOnClicked;
        
        if (_track.HasArtwork)
            _ = UpdateArtwork();
    }

    private void FavoritesOnClicked(Button sender, EventArgs args)
    {
        _favoriteService.SetTrackAsFavorite(_track.Id, !_track.IsFavorite);
        _track.IsFavorite = !_track.IsFavorite;
        UpdateFavorite();
    }

    private async Task UpdateArtwork()
    {
        var albumArt = await _fileService.GetFileAsync(FileType.AlbumArt, _track.AlbumId);
        if  (albumArt == null || albumArt.Length == 0)
            return;
        
        using var bytes = Bytes.New(albumArt);
        using var texture = Texture.NewFromBytes(bytes);
        _albumArt.SetFromPaintable(texture);
    }

    private void UpdateFavorite()
    {
        _favoritesImage.SetFromIconName(_track.IsFavorite ? "starred-symbolic" : "non-starred-symbolic");
    }
    
    public void UpdateState(PlayerState state)
    {
        switch (state)
        {
            case PlayerState.Selected:
            case PlayerState.Starting:
                LoadingTrack();
                break;
            case PlayerState.Playing:
                StartTrack();
                break;
            case PlayerState.Paused:
                StopTrack();
                break;
            default:
                ClearTrack();
                break;
        }
    }

    private void LoadingTrack()
    {
        _status.SetVisible(false);
        _spinner.SetVisible(true);
        SetTitle($"<b>{Markup.EscapeText(_track.Name ?? string.Empty)}</b>");
    }
    
    private void StartTrack()
    {
        _spinner.SetVisible(false);
        _status.SetVisible(true);
        _status.SetFromIconName("media-playback-start-symbolic");
        SetTitle($"<b>{Markup.EscapeText(_track.Name ?? string.Empty)}</b>");
    }

    private void ClearTrack()
    {
        _spinner.SetVisible(false);
        _status.SetVisible(true);
        _status.SetFromIconName(null);
        SetTitle(Markup.EscapeText(_track.Name ?? string.Empty));
    }

    private void StopTrack()
    {
        _spinner.SetVisible(false);
        _status.SetVisible(true);
        _status.SetFromIconName("media-playback-pause-symbolic");
        SetTitle($"<b>{Markup.EscapeText(_track.Name ?? string.Empty)}</b>");
    }
    
    public override void Dispose()
    {
        _albumArt.Clear();
        base.Dispose();
    }
}