using GObject;
using Gtk;
using JellyTune.Shared.Controls;
using JellyTune.Shared.Events;
using JellyTune.Shared.Services;
using AlertDialog = Adw.AlertDialog;

namespace JellyTune.Gnome.Views;

[Subclass<AlertDialog>(qualifiedName: "JellyTuneDownloadProgressAlert")]
[Template<AssemblyResource>("JellyTune.Gnome.Blueprints.download_progress_alert.ui")]
public partial class DownloadProgressAlert
{
    private IDownloadService _downloadService;
    
    [Connect] private Gtk.ProgressBar _downloadProgress;
    
    public static DownloadProgressAlert NewWithValues(IDownloadService downloadService)
    {
        var obj = NewWithProperties([]);
        obj._downloadService = downloadService;
        obj.InitializeController();
        return obj;
    }
    
    private void InitializeController()
    {
        _downloadService.OnDownloadProgressChanged += DownloadServiceOnDownloadProgressChanged;
    }

    private void DownloadServiceOnDownloadProgressChanged(object? sender, DownloadArgs e)
    {
        var progress = e.TrackNumber;
        var totalProgress = e.TotalTrackCount;
        if (progress.HasValue && totalProgress.HasValue)
        {
            var currentProgress = progress.Value / (double)totalProgress.Value;
            _downloadProgress.SetFraction(currentProgress);
            _downloadProgress.SetText($"Downloading: {progress}/{totalProgress}");
        }
        else
        {
            CloseResponse = "close";
            Close();
        }
    }

    public override void Dispose()
    {
        _downloadService.OnDownloadProgressChanged -= DownloadServiceOnDownloadProgressChanged;
        base.Dispose();
    }
}