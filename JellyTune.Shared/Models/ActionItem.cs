using JellyTune.Shared.Enums;

namespace JellyTune.Shared.Models;

public class ActionItem
{
    public ActionItemType? Type { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public string? IconName { get; set; }
}