using JellyTune.Shared.Models;
using JellyTune.Shared.Services;

namespace JellyTune.Shared.Controls;

public class PreferencesController
{
    private IConfigurationService _configurationService;
    private IJellyTuneApiService _jellyTuneApiService;
    private IDownloadService _downloadService;

    public IConfigurationService ConfigurationService => _configurationService;
    public IJellyTuneApiService JellyTuneApiService => _jellyTuneApiService;
    public IDownloadService DownloadService => _downloadService;
    
    public PreferencesController(IConfigurationService configurationService, IJellyTuneApiService jellyTuneApiService, IDownloadService downloadService)
    {
        _configurationService = configurationService;
        _jellyTuneApiService = jellyTuneApiService;
        _downloadService = downloadService;
    }
}