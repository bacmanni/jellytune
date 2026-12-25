namespace JellyTune.Shared.Services;

public class FavoritesService : IFavoriteService
{
    private readonly IJellyTuneApiService _jellyTuneApiService;

    public FavoritesService(IJellyTuneApiService jellyTuneApiService)
    {
        _jellyTuneApiService = jellyTuneApiService;
    }

    /// <summary>
    /// Set or remove track from favorites
    /// </summary>
    /// <param name="trackId"></param>
    /// <param name="isFavorite"></param>
    public void SetTrackAsFavorite(Guid trackId, bool isFavorite)
    {
        _ = _jellyTuneApiService.SetTrackAsFavoriteAsync(trackId, isFavorite, CancellationToken.None);
    }
}