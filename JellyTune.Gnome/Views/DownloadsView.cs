using GObject;
using Gtk;
using JellyTune.Gnome.Helpers;
using JellyTune.Shared.Controls;
using Dialog = Adw.Dialog;

namespace JellyTune.Gnome.Views;

[Subclass<Dialog>(qualifiedName: "JellyTuneDownloadsView")]
[Template<AssemblyResource>("JellyTune.Gnome.Blueprints.downloads.ui")]
public partial class DownloadsView
{
    private DownloadsController _controller;
    
    [Connect] private Adw.Spinner _spinner;
    [Connect] private Revealer _results;
    [Connect] private ListBox _downloads;
    
    public static DownloadsView NewWithValues(DownloadsController controller)
    {
        var obj = NewWithProperties([]);
        obj._controller = controller;
        obj.InitializeController();
        return obj;
    }
    
    private void InitializeController()
    {
        _controller.OnDownloadsChanged += ControllerOnDownloadsChanged;
    }

    private void DeleteDownloadRow(Guid downloadId)
    {
        var download = _controller.Downloads.FirstOrDefault(d => d.Id == downloadId);
        if (download == null) return;
        
        _controller.Downloads.Remove(download);
        _controller.DownloadService.DeleteParent(downloadId);

        if (_controller.Downloads.Count == 0)
            Close();
    }
    
    private void ControllerOnDownloadsChanged(object? sender, EventArgs e)
    {
        GtkHelper.GtkDispatch(() =>
        {
            foreach (var download in _controller.Downloads)
            {
                var child = DownloadRow.NewWithValues(_controller.DownloadService, download);
                child.OnRowDeleted += (o, args) =>
                {
                    if (o is not DownloadRow downloadRow) return;
                    _downloads.Remove(downloadRow);
                    DeleteDownloadRow(args.Id);
                };
                
                _downloads.Append(child);
            }
            
            _spinner.SetVisible(false);
            _results.SetVisible(true);
            _results.SetRevealChild(true);
        });
    }

    public void OpenView(Widget parent)
    {
        _spinner.SetVisible(true);
        _results.SetVisible(false);
        _results.SetRevealChild(false);
        _downloads.RemoveAll();
        Present(parent);
    }
    
    public override void Dispose()
    {
        _controller.OnDownloadsChanged -= ControllerOnDownloadsChanged;
        base.Dispose();
    }
}