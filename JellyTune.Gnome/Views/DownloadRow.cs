using Adw;
using GLib;
using GObject;
using Gtk;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using JellyTune.Shared.Services;

namespace JellyTune.Gnome.Views;

[Subclass<Gtk.ListBoxRow>(qualifiedName: "JellyTuneDownloadRow")]
[Template<AssemblyResource>("JellyTune.Gnome.Blueprints.download_row.ui")]
public partial class DownloadRow
{
    private IDownloadService _downloadService;
    private Download _download;
    
    [Connect] private Button _deleteRow;
    [Connect] private ActionRow _actionRow;
    [Connect] private Revealer _revealer;
    
    public event EventHandler<DeleteArgs>? OnRowDeleted;
    
    public static DownloadRow NewWithValues(IDownloadService downloadService, Download download)
    {
        var obj = NewWithProperties([]);
        obj._downloadService = downloadService;
        obj._download = download;
        obj.InitializeController();
        return obj;
    }

    private void InitializeController()
    {
        Activatable = true;
        Focusable = true;
        Selectable = false;

        _deleteRow.OnClicked += DeleteRowOnClicked;
        
        _actionRow.SetTitle(Markup.EscapeText(_download.Name ?? string.Empty));
        
        var subtitle = new List<string>
        {
            _download.Type == DownloadType.Album ? "Album" : "Playlist",
            $"{_download.Count} tracks",
            $"{_downloadService.GetHumanReadableSize(_download.Size)}"
        };
        
        _actionRow.SetSubtitle(string.Join(", ", subtitle));
    }

    private void DeleteRowOnClicked(Button sender, EventArgs args)
    {
        _revealer.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() != "child-revealed")
                return;

            if (!_revealer.ChildRevealed)
                OnRowDeleted?.Invoke(this, new DeleteArgs() { Id = _download.Id });
        };

        // If this is the last downloaded item, we skip animation
        if (_downloadService.GetParentCount() <= 1)
        {
            OnRowDeleted?.Invoke(this, new DeleteArgs() { Id = _download.Id });
        }
        else
        {
            _revealer.SetRevealChild(false);
        }
    }
}