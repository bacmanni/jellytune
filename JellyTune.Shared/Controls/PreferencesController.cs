using System.Timers;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using JellyTune.Shared.Services;
using Timer = System.Timers.Timer;

namespace JellyTune.Shared.Controls;

public class PreferencesController
{
    private IConfigurationService _configurationService;
    private IJellyTuneApiService _jellyTuneApiService;
    private IDownloadService _downloadService;

    public IConfigurationService ConfigurationService => _configurationService;
    public IJellyTuneApiService JellyTuneApiService => _jellyTuneApiService;
    public IDownloadService DownloadService => _downloadService;

    public event EventHandler<RescanArgs>? OnRescanUpdated;
    
    private CancellationTokenSource? _rescanCts;
    private Timer? _rescanTimer;
    private readonly int _rescanTime = 5000;
    
    public PreferencesController(IConfigurationService configurationService, IJellyTuneApiService jellyTuneApiService, IDownloadService downloadService)
    {
        _configurationService = configurationService;
        _jellyTuneApiService = jellyTuneApiService;
        _downloadService = downloadService;
    }

    public void RequestRescan()
    {
        _jellyTuneApiService.RequestLibraryRescanAsync();
        _rescanTimer?.Close();
        _rescanTimer?.Dispose();

        _rescanTimer = new Timer(_rescanTime);
        _rescanTimer.Elapsed += RescanTimerOnElapsed;
        _rescanTimer.Start();
    }

    private async Task CheckLibraryRescanStatus(CancellationToken token)
    {
        try
        {
            var status = await _jellyTuneApiService.CheckLibraryRescanStatus(token);
            OnRescanUpdated?.Invoke(this, new RescanArgs() { Info = new RescanInfo()
            {
                IsRunning = status.IsRunning,
                Progress = status.Progress,
                LastResult = status.LastResult
            }});

            if (!status.IsRunning)
            {
                _rescanTimer?.Close();
                _rescanTimer?.Dispose();
                _rescanTimer = null;
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void RescanTimerOnElapsed(object? sender, ElapsedEventArgs e)
    {
        _rescanCts?.Cancel();
        _rescanCts?.Dispose();
        _rescanCts = new CancellationTokenSource();
        var token = _rescanCts.Token;
        _ = CheckLibraryRescanStatus(token);
    }

    public bool IsRescanning()
    {
        return _rescanTimer != null;
    }
}