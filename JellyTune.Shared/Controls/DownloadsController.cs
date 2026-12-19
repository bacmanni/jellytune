using JellyTune.Shared.Models;
using JellyTune.Shared.Services;

namespace JellyTune.Shared.Controls;

public class DownloadsController
{
    private IConfigurationService _configurationService;
    private IJellyTuneApiService _jellyTuneApiService;
    private IDownloadService _downloadService;
    
    public IDownloadService DownloadService => _downloadService;
    
    public List<Download> Downloads { get; private set; } = [];
    
    public event EventHandler<EventArgs>? OnDownloadsChanged;
    
    public DownloadsController(IConfigurationService configurationService, IJellyTuneApiService jellyTuneApiService,
        IDownloadService downloadService)
    {
        _configurationService = configurationService;
        _jellyTuneApiService = jellyTuneApiService;
        _downloadService = downloadService;
    }
    
    public async Task UpdateDownloadsAsync()
    {
        Downloads.Clear();
        var parents = _downloadService.GetDownloadedParents();
        var result = await _jellyTuneApiService.GetDownloadsAsync(parents.Select(p => p.Id));
        result.ForEach(d =>
        {
            d.Size = parents.FirstOrDefault(p => p.Id == d.Id)?.Size ?? 0;
            d.Count = parents.FirstOrDefault(p => p.Id == d.Id)?.Count ?? 0;
        });
        
        Downloads.AddRange(result);
        
        OnDownloadsChanged?.Invoke(this, EventArgs.Empty);
    }
}