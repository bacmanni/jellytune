namespace JellyTune.Shared.Services;

public interface IFavoriteService
{
    public void SetTrackAsFavorite(Guid trackId, bool isFavorite);
}