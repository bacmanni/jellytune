using Adw;
using GObject;
using Gtk;
using JellyTune.Shared.Controls;

namespace JellyTune.Gnome.Views;

[Subclass<ScrolledWindow>(qualifiedName: "JellyTuneFavoriteTracks")]
[Template<AssemblyResource>("JellyTune.Gnome.Blueprints.favorite_tracks.ui")]
public partial class FavoriteTracksView
{
    private FavoriteTracksController _controller;
    
    [Connect] private Adw.Spinner _spinner;
    [Connect] private Clamp _results;
    [Connect] private ListBox _favoriteTracksList;
    
    public static FavoriteTracksView NewWithValues(FavoriteTracksController controller)
    {
        var obj = NewWithProperties([]);
        obj._controller = controller;
        obj.InitializeController();
        return obj;
    }

    private void InitializeController()
    {

    }
}