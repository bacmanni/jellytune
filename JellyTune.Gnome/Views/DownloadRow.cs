using Adw;
using GLib;
using GObject;
using Gtk;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using JellyTune.Shared.Services;

namespace JellyTune.Gnome.Views;

[Subclass<ActionRow>(qualifiedName: "JellyTuneDownloadRow")]
[Template<AssemblyResource>("JellyTune.Gnome.Blueprints.download_row.ui")]
public partial class DownloadRow
{
    private IDownloadService _downloadService;
    private Download _download;
    
    [Connect] private Button _deleteRow;
    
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

        _deleteRow.OnClicked += (sender, args) =>
        {
            OnRowDeleted?.Invoke(this, new DeleteArgs() { Id = _download.Id });
        };
        
        SetTitle(Markup.EscapeText(_download.Name ?? string.Empty));
        
        var subtitle = new List<string>
        {
            _download.Type == DownloadType.Album ? "Album" : "Playlist",
            $"{_download.Count} tracks",
            $"{_downloadService.GetHumanReadableSize(_download.Size)}"
        };
        
        SetSubtitle(string.Join(", ", subtitle));
    }
}