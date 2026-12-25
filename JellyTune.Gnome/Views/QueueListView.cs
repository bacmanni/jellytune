using GObject;
using Gtk;
using JellyTune.Gnome.Enums;
using JellyTune.Gnome.Helpers;
using JellyTune.Gnome.Models;
using JellyTune.Shared.Controls;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using ListBox = Gtk.ListBox;

namespace JellyTune.Gnome.Views;

[Subclass<ScrolledWindow>(qualifiedName: "JellyTuneQueueListView")]
[Template<AssemblyResource>("JellyTune.Gnome.Blueprints.queue_list.ui")]
public partial class QueueListView
{
    private QueueListController  _controller;
    
    [Connect] private ListBox _queueList;

    public static QueueListView NewWithValues(QueueListController controller)
    {
        var obj = NewWithProperties([]);
        obj._controller = controller;
        obj.InitializeController();
        return obj;
    }

    private void InitializeController()
    {
        _controller.OnQueueUpdated += ControllerOnQueueUpdated;
        _controller.PlayerService.OnPlayerStateChanged += OnPlayerStateChanged;
        _queueList.OnRowActivated += QueueListOnRowActivated;
    }

    private void OnPlayerStateChanged(object? sender, PlayerStateArgs args)
    {
        if (args.State is PlayerState.Playing or PlayerState.Paused or PlayerState.None or PlayerState.Stopped)
        {
            UpdateRowState();
        }
    }

    private void QueueListOnRowActivated(ListBox sender, ListBox.RowActivatedSignalArgs args)
    {
        var row = args.Row as TrackRow;
        if (row is null)
            return;
                
        _controller.PlayerService.StartTrackAsync(row.TrackId, row.TrackIndex);
    }

    private void ControllerOnQueueUpdated(object? sender, QueueArgs e)
    {
        GtkHelper.GtkDispatch(() =>
        {
            var properties = new List<RowProperty>() { RowProperty.Extended };
        
            if (_controller.ConfigurationService.Get().ShowFavoriteEdit)
                properties.AddRange(RowProperty.FavoriteEdit);
            
            _queueList.RemoveAll();
            foreach (var track in _controller.Tracks)
            {
                var state = _controller.PlayerService.GetTrackState(track.Id, track.Index, PlayerSource.QueueList);

                var row = TrackRow.NewWithValues(_controller.FavoriteService, _controller.PlayerService, _controller.FileService, track, state,
                    properties);
                _queueList.Append(row);
            } 
        });
    }

    private void UpdateRowState()
    {
        GtkHelper.GtkDispatch(() =>
        {
            for (var i = 0; i < _controller.Tracks.Count; i++)
            {
                var row = _queueList.GetRowAtIndex(i) as TrackRow;
                if (row == null)  continue;

                var state = _controller.PlayerService.GetTrackState(row.TrackId, row.TrackIndex, PlayerSource.QueueList);
                row.UpdateState(state);
            }
        });
    }

    public override void Dispose()
    {
        _controller.OnQueueUpdated -= ControllerOnQueueUpdated;
        _queueList.OnRowActivated -= QueueListOnRowActivated;
        _controller.PlayerService.OnPlayerStateChanged -= OnPlayerStateChanged;
        base.Dispose();
    }
}