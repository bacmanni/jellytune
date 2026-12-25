using GObject;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Models;
using Object = GObject.Object;

namespace JellyTune.Gnome.Models;

[Subclass<Object>]
public partial class ListRow
{
    public Guid Id  { get; set; }
    public string Title { get; set; }
    public string Description { get; set; }
    public string IconName { get; set; }
    public ActionItemType? ActionType { get; set; }
    public bool HasArtwork { get; set; }
    public FileType FileType { get; set; }
    
    public static ListRow New(ActionItem item)
    {
        var row = NewWithProperties([]);
        row.Id = Guid.Empty;
        row.Title = item.Title ?? string.Empty;
        row.Description = item.Description ?? string.Empty;
        row.ActionType = item.Type;
        row.HasArtwork = false;
        row.IconName = item.IconName ?? string.Empty;
        return row;
    }
    
    public static ListRow New(ListItem item)
    {
        var row = NewWithProperties([]);
        row.Id = item.Id;
        row.Title = item.Title ?? string.Empty;
        row.Description = item.Description ?? string.Empty;
        row.HasArtwork = item.HasArtwork;
        row.FileType = item.ArtworkFiletype;
        return row;
    }
}