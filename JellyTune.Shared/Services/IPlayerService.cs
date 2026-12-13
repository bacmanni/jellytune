using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;

namespace JellyTune.Shared.Services;

public interface IPlayerService 
{
    public event EventHandler<PlayerStateArgs> OnPlayerStateChanged;
    public event EventHandler<PlayerPositionArgs> OnPlayerPositionChanged;
    public event EventHandler<PlayerVolumeArgs> OnPlayerVolumeChanged;
    public event EventHandler<EventArgs>? OnTracksChanged;
    public void SelectTrack(Guid trackId, int index);
    public bool IsSelectedTrack(Guid? trackId = null);
    public void NetworkAvailabilityChanged(bool isOnline);
    public Task StartTrackAsync(Guid trackId, int index);
    public Task StartTrackAsync();
    public void StopTrack();
    public void PauseTrack();
    public void SeekTrack(double seconds);
    public bool IsPlaying();
    public bool IsPaused();
    public void ShuffleTracks();
    public bool HasTracks(bool countSelected = true);
    public Task NextTrackAsync();
    public Task PreviousTrackAsync();
    public Guid? GetSelectedTrackId();
    public bool IsPlayingTrack(Guid trackId, int index, Guid? albumId = null);
    byte[]? GetArtwork();
    public Track? GetSelectedTrack();
    public Album? GetSelectedAlbum();
    public List<Track> GetTracks();
    public int AddTrack(Track track);
    public void AddTracks(List<Track> tracks, Guid parentId);
    public void ClearTracks();
    public PlayerState GetTrackState(Guid trackId, int index, PlayerSource source);
    public bool HasNextTrack();
    public bool HasPreviousTrack();
    public Task StartOrPauseTrackAsync();
    public PlayerState GetPlaybackState();
    public double GetVolume();
    public int GetVolumePercent();
    public void SetVolumePercent(int? percent);
    public void SetVolume(double volume);
    public void IncreaseVolumePercent();
    public void DecreaseVolumePercent();
    public bool IsMuted();
    public void SetMuted(bool muted);
    public void RemoveTrack(Guid trackId, int index);
    public PlayerState GetTrackState(Guid trackId);
    public Task AddTracks(List<Guid> trackIds, Guid parentId, CancellationToken cancellationToken);
    void SelectTrack();
    public Task UpdatePlayStateAsync();
    public Task AppendTracksAsync(List<Guid> trackIds);
    public Task InsertTracksAsync(List<Guid> trackIds);
    public void ResumeTrackAsync();
    public void SetWebSocketStatus(bool isConnected);
}