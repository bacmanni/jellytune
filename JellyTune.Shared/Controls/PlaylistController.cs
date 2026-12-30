using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using JellyTune.Shared.Services;

namespace JellyTune.Shared.Controls;

public class PlaylistController : ListController, IDisposable
{
    private readonly IJellyTuneApiService _jellyTuneApiService;
    private readonly IConfigurationService _configurationService;

    public event EventHandler<Guid>? OnPlaylistClicked;
    public event EventHandler<ActionItemType>? OnPlaylistActionClicked;
    
    public PlaylistController(IJellyTuneApiService jellyTuneApiService, IConfigurationService configurationService, IFileService fileService) : base(configurationService, fileService)
    {
        _jellyTuneApiService = jellyTuneApiService;
        _configurationService = configurationService;

        OnItemClicked += ListControllerOnItemClicked;
        OnActionItemClicked += ListControllerOnActionItemClicked;
        
        _configurationService.OnSaved += ConfigurationServiceOnSaved;
        UpdateAction(_configurationService.Get().ShowMixOfFavorites);
    }

    private void ConfigurationServiceOnSaved(object? sender, ConfigurationArgs e)
    {
        if (e.Changes.ContainsKey("ShowMixOfFavorites"))
        {
            if (e.Configuration.ShowMixOfFavorites)
            {
                UpdateAction(true);
                _ = RefreshAsync();
            }
            else
            {
                UpdateAction(false);
                _ = RefreshAsync();
            }
        }
    }

    private void UpdateAction(bool show)
    {
        if (show)
        {
            ActionItems.Add(new ActionItem()
            {
                Type = ActionItemType.MixOfFavorites,
                Title = "Mix of favorites",
                Description = "shuffled list from favorites",
                IconName = "starred-symbolic"
            });
        }
        else
        {
            var foundAction = ActionItems.FirstOrDefault(i => i.Type == ActionItemType.MixOfFavorites);
            if (foundAction != null)
                ActionItems.Remove(foundAction);
        }
    }
    
    private void ListControllerOnActionItemClicked(object? sender, ActionItemType e)
    {
        OnPlaylistActionClicked?.Invoke(this, e);
    }

    private void ListControllerOnItemClicked(object? sender, Guid e)
    {
        OnPlaylistClicked?.Invoke(this, e);
    }

    /// <summary>
    /// Refresh playlist data
    /// </summary>
    /// <param name="reload"></param>
    public async Task RefreshAsync(bool reload = false)
    {
        if (Guid.TryParse(_configurationService.Get().PlaylistCollectionId, out var playlistCollectionId))
        {
            SetCollectionId(playlistCollectionId);
            
            if (reload)
                ClearCache();
            
            SetLoading(true);
            SetCollectionId(playlistCollectionId);
            await GetFromCacheAsync();

            if (UpdateFromServer() || reload)
            {
                var playlists = await _jellyTuneApiService.GetPlaylistsAsync(playlistCollectionId);
                AddOrUpdateItems(GetListItem(playlists));
                SetToCache();
            }
        }
        else
        {
            RemoveItems();
            SetLoading(false);
        }
    }

    private List<ListItem> GetListItem(List<Playlist> playlists)
    {
        var listItems = new List<ListItem>();
        foreach (var playlist in playlists)
        {
            listItems.Add(new ListItem
            {
                Id = playlist.Id,
                Title = playlist.Name,
                Description = playlist.Duration == null ? $"{playlist.TrackCount} tracks" : $"{playlist.TrackCount} tracks, {playlist.Duration.Value.TotalHours:N1}h",
                HasArtwork = playlist.HasArtwork,
                ArtworkFiletype = FileType.Playlist
            });
        }
        
        return listItems;
    }
    
    public void Dispose()
    {
        OnItemClicked -= ListControllerOnItemClicked;
    }
}