using Adw;
using GObject;
using Gtk;
using JellyTune.Gnome.Enums;
using JellyTune.Gnome.Helpers;
using JellyTune.Shared.Controls;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;

namespace JellyTune.Gnome.Views;

[Subclass<ScrolledWindow>(qualifiedName: "JellyTuneFavoriteTracks")]
[Template<AssemblyResource>("JellyTune.Gnome.Blueprints.favorite_tracks.ui")]
public partial class FavoriteTracksView
{
    private FavoriteTracksController _controller;
    
    [Connect] private Adw.Spinner _spinner;
    [Connect] private Clamp _results;
    [Connect] private ListBox _favoriteTracksList;
    
    public static FavoriteTracksView NewWithValues(FavoriteTracksController controller)
    {
        var obj = NewWithProperties([]);
        obj._controller = controller;
        obj.InitializeController();
        return obj;
    }

    private void InitializeController()
    {
        _controller.OnFavoriteTracksStateChanged += ControllerOnFavoriteTracksStateChanged;
        _favoriteTracksList.OnRowActivated += FavoriteTracksListOnRowActivated;
    }

    private void ControllerOnFavoriteTracksStateChanged(object? sender, ListUpdateArgs e)
    {
        if (e.Loading)
        {
            _results.SetVisible(false);
            _spinner.SetVisible(true);
            return;
        }
     
        var updateTrackState = e.UpdateTrackState;
        var trackId = e.SelectedTrackId;
        
        GtkHelper.GtkDispatch(() =>
        {
            if (updateTrackState)
            {
                if (trackId.HasValue)
                    UpdateTrackState();
                
                return;
            }
        
            var properties = new List<RowProperty>() { RowProperty.Queue, RowProperty.Extended };
            
            _favoriteTracksList.RemoveAll();
            foreach (var track in _controller.Tracks)
            {
                var state = _controller.PlayerService.GetTrackState(track.Id, track.Index, PlayerSource.Playlist);
                var row = TrackRow.NewWithValues(_controller.FavoriteService, _controller.PlayerService, _controller.FileService, track, state,
                    properties);
                _favoriteTracksList.Append(row);
            }
        });
        
        _spinner.SetVisible(false);
        _results.SetVisible(true);
    }

    private void FavoriteTracksListOnRowActivated(ListBox sender, ListBox.RowActivatedSignalArgs args)
    {
        if (args.Row is TrackRow row)
        {
            _controller.PlayerService.AddTracks(_controller.Tracks, Guid.Empty);
            _controller.PlayerService.SelectTrack(row.TrackId, row.TrackIndex);
            _controller.PlayerService.StartOrPauseTrackAsync();
        }
    }

    private void UpdateTrackState()
    {
        for (var i = 0; i < _controller.Tracks.Count; i++)
        {
            var row = _favoriteTracksList.GetRowAtIndex(i) as TrackRow;
            if (row == null)  continue;
            
            var state = _controller.PlayerService.GetTrackState(row.TrackId, row.TrackIndex, PlayerSource.Playlist);
            row.UpdateState(state);
        }
    }
    
    public override void Dispose()
    {
        _controller.OnFavoriteTracksStateChanged -= ControllerOnFavoriteTracksStateChanged;
        _favoriteTracksList.OnRowActivated -= FavoriteTracksListOnRowActivated;
        base.Dispose();
    }
}