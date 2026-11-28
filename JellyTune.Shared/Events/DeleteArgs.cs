namespace JellyTune.Shared.Events;

public class DeleteArgs : EventArgs
{
    public Guid Id { get; set; }
}