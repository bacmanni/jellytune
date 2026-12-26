using System.Collections.Concurrent;
using System.Timers;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Components;
using SoundFlow.Enums;
using SoundFlow.Interfaces;
using SoundFlow.Providers;
using SoundFlow.Structs;
using Task = System.Threading.Tasks.Task;
using Timer = System.Timers.Timer;

namespace JellyTune.Shared.Services;

public sealed class PlayerService : IPlayerService, IDisposable
{
    private readonly IJellyTuneApiService _jellyTuneApiService;
    private readonly IFileService _fileService;
    private readonly IDownloadService _downloadService;
    private readonly IConfigurationService _configurationService;
    
    private readonly MiniAudioEngine _engine = new();
    private readonly AudioFormat _format = AudioFormat.Dvd;
    private readonly AudioPlaybackDevice? _device;
    private ISoundDataProvider? _dataProvider;
    private SoundPlayer? _player;
    private bool _networkDisconnected;
    private CancellationTokenSource? _cancellationTokenSource;
    private CancellationTokenSource? _updateCts;
    private Timer? _playTimer;

    /// <summary>
    /// Id of the tracks source
    /// </summary>
    private Guid _parentId;
    
    /// <summary>
    /// Currently selected album
    /// </summary>
    private Album? Album { get; set; }
    
    /// <summary>
    /// Currently selected albums tracks
    /// </summary>
    private ConcurrentBag<Track> Tracks { get; } = [];

    /// <summary>
    /// Play is activated from
    /// </summary>
    private PlayerSource? _playerSource;
    
    /// <summary>
    /// Album artwork if found
    /// </summary>
    private byte[]? Artwork { get; set; }

    /// <summary>
    /// Currently starting track
    /// </summary>
    private Guid? _startingTrack;
    
    /// <summary>
    /// Index for currently starting track
    /// </summary>
    private int? _startingTrackIndex;
    
    /// <summary>
    /// Currently selected track
    /// </summary>
    private Track? _selectedTrack;
    
    /// <summary>
    /// Currently started track
    /// </summary>
    private Track? _playingTrack;

    /// <summary>
    /// Currently active play session
    /// </summary>
    private string? _playSessionId;

    /// <summary>
    /// This should be set to true when websocket is connected
    /// </summary>
    private bool _isWebSocketConnected {  get; set; }
    
    /// <summary>
    /// Event for all playing related changes
    /// </summary>
    public event EventHandler<PlayerStateArgs>? OnPlayerStateChanged;
    
    /// <summary>
    /// Updates currently playing track position
    /// This is called actively so use only if needed
    /// </summary>
    public event EventHandler<PlayerPositionArgs>? OnPlayerPositionChanged;

    /// <summary>
    /// Called when volume changes
    /// </summary>
    public event EventHandler<PlayerVolumeArgs>? OnPlayerVolumeChanged;
    
    /// <summary>
    /// Tracks are update
    /// </summary>
    public event EventHandler<EventArgs>? OnTracksChanged;

    public PlayerService(IJellyTuneApiService jellyTuneApiService, IFileService fileService, IDownloadService downloadService, IConfigurationService configurationService)
    {
        _jellyTuneApiService = jellyTuneApiService;
        _fileService = fileService;
        _downloadService = downloadService;
        _configurationService = configurationService;
        
        try
        {
            var defaultDevice = _engine.PlaybackDevices.FirstOrDefault(x => x.IsDefault);
            _device = _engine.InitializePlaybackDevice(defaultDevice, _format);
            _device.Start();
        }
        catch (Exception)
        {
            Console.WriteLine("Failed to start default audio device");
        }
    }

    public void NetworkAvailabilityChanged(bool isOnline)
    {
        if (!isOnline)
            if (!_networkDisconnected)
                _networkDisconnected = true;
    }

    private async Task OpenAlbumWithoutTracksAsync(Guid albumId, CancellationToken cancellationToken = default)
    {
        PlayerStateChanged(new PlayerStateArgs(PlayerState.Loading));

        try
        {
            var album = await _jellyTuneApiService.GetAlbumAsync(albumId, cancellationToken);
            Album = album ?? throw new Exception($"Album with id {albumId} not found");
            _selectedTrack = null;

            PlayerStateChanged(new PlayerStateArgs(PlayerState.LoadedInfo, album, Tracks.ToList()));

            if (album.HasArtwork)
            {
                Artwork = await _jellyTuneApiService.GetPrimaryArtAsync(albumId);
                PlayerStateChanged(new PlayerStateArgs(PlayerState.LoadedArtwork, album, Tracks.ToList()));
            }
            else
            {
                Artwork = null;
                PlayerStateChanged(new PlayerStateArgs(PlayerState.LoadedArtwork, album, Tracks.ToList()));
            }
        }
        catch (OperationCanceledException)
        {
            // A newer OpenAlbum call cancelled this one.
        }
    }

    private async Task OpenAlbumAsync(Guid albumId, CancellationToken cancellationToken = default)
    {
        PlayerStateChanged(new PlayerStateArgs(PlayerState.Loading));
        
        try
        {
            var album = await _jellyTuneApiService.GetAlbumAsync(albumId, cancellationToken);
            if (album == null)
                throw new Exception($"Album with id {albumId} not found");
        
            var tracks = await _jellyTuneApiService.GetTracksAsync(album.Id, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();

            Album = album;
            
            Tracks.Clear();
            foreach (var track in tracks)
                Tracks.Add(track);
        
            OnTracksChanged?.Invoke(this, EventArgs.Empty);
            _selectedTrack = null;

            PlayerStateChanged(new PlayerStateArgs(PlayerState.LoadedInfo, album, tracks));

            if (album.HasArtwork)
            {
                var artwork = await _jellyTuneApiService.GetPrimaryArtAsync(albumId);
                cancellationToken.ThrowIfCancellationRequested();
                Artwork = artwork;
                
                PlayerStateChanged(new PlayerStateArgs(PlayerState.LoadedArtwork, album, tracks));
            }
            else
            {
                Artwork = null;
                PlayerStateChanged(new PlayerStateArgs(PlayerState.LoadedArtwork, album, tracks));
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
    
    private void PlayerStateChanged(PlayerStateArgs e)
    {
        OnPlayerStateChanged?.Invoke(this, e);
    }
    
    private async Task PlayTrackAsync(CancellationToken cancellationToken)
    {
        if (_selectedTrack == null)
            return;

        try
        {
            var trackId = _selectedTrack.Id;
            var index = _selectedTrack.Index;
            int? position = null;

            // Create session
            if (string.IsNullOrWhiteSpace(_playSessionId))
            {
                var existingSession = await _jellyTuneApiService.GetPlaySessionAsync();

                if (!string.IsNullOrWhiteSpace(existingSession))
                {
                    _playSessionId = existingSession;
                }
                else
                {
                    _playSessionId = await _jellyTuneApiService.StartPlaySessionAsync(trackId, [.. Tracks]);
                }
            }

            cancellationToken.ThrowIfCancellationRequested();
            
            // Check player status
            if (_player != null)
            {
                // Still same as selected, so we keep playing
                if (_playingTrack != null && trackId == _playingTrack.Id && _playingTrack.Index == index)
                {
                    if (_dataProvider != null)
                    {
                        position = _dataProvider.Position;
                    }

                    if (!_networkDisconnected)
                    {
                        _player.Play();
                        return;
                    }

                    _networkDisconnected = false;
                }

                StopPlaying(false);
            }
            
            cancellationToken.ThrowIfCancellationRequested();
            _playingTrack = Tracks.FirstOrDefault(t => t.Id == trackId && t.Index == index);

            // Get stream url and start playing
            // Check first if we can use local file
            if (_device != null)
            {
                _dataProvider?.Dispose();

                // Check if we have local copy of track
                if (_downloadService.HasTrackFile(_parentId, _selectedTrack))
                {
                    Console.WriteLine("Streaming track from device");
                    var stream = _downloadService.GetAudioStream(_parentId, _playingTrack);
                    
                    if (position.HasValue)
                        stream.Seek(position.Value, SeekOrigin.Begin);
                    
                    _dataProvider =  new StreamDataProvider(_engine, _format, stream);
                }
                else
                {
                    Console.WriteLine("Streaming track from server");
                    var streamingUrl = _jellyTuneApiService.GetAudioStreamUrl(_playSessionId ?? string.Empty, trackId, position);
                
                    if (string.IsNullOrWhiteSpace(streamingUrl))
                        throw new Exception($"Streaming url for track with id {trackId} not found");

                    _dataProvider = new NetworkDataProvider(_engine, _format, streamingUrl);
                }
                
                _player = new SoundPlayer(_engine, _device.Format, _dataProvider);
                _device.MasterMixer.AddComponent(_player);
                _player.IsLooping = false;
                _player.Play();

                var muted = IsMuted();
                var volume = GetVolumePercent();

                OnPlayerVolumeChanged?.Invoke(this, new PlayerVolumeArgs { IsMuted = muted, Volume = volume });

                _player.PlaybackEnded += async (_, _) => await OnPlaybackEnded();
                _playTimer?.Close();
                _playTimer?.Dispose();

                _playTimer = new Timer(250);
                _playTimer.Elapsed += TimerOnElapsed;
                _playTimer.Start();

                await UpdatePlayStateAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // Playback cancelled. Do cleanup
            _player?.Stop();
            _player?.Dispose();
            _playTimer?.Close();
            _playTimer?.Dispose();
            _dataProvider?.Dispose();
        }
    }

    private void TimerOnElapsed(object? sender, ElapsedEventArgs e)
    {
        if (_player is { State: PlaybackState.Playing })
        {
            double seconds = _player.Time;
            OnPlayerPositionChanged?.Invoke(this, new PlayerPositionArgs { Position = seconds });
        }
    }

    private Task OnPlaybackEnded()
    {
        _ = NextTrackAsync();
        return Task.CompletedTask;
    }

    private void StopPlaying(bool endPlayback = true)
    {
        if (_playingTrack == null && _selectedTrack == null)
            return;
        
        if (_player != null)
        {
            _player.PlaybackEnded -= playerOnPlaybackEnded;

            var trackId = _playingTrack?.Id ?? _selectedTrack?.Id;
            if (endPlayback && !string.IsNullOrWhiteSpace(_playSessionId) && trackId.HasValue)
                _jellyTuneApiService.StopPlaybackAsync(_playSessionId, trackId.Value, Tracks.ToList());

            _player?.Stop();
            
            if (_device is not null && _player is not null)
                _device.MasterMixer.RemoveComponent(_player);
            
            _player?.Dispose();
            _dataProvider?.Dispose();
            _player = null;
            _dataProvider = null;
        }

        _playingTrack = null;
        
        if (endPlayback)
        {
            _startingTrack = null;
            _startingTrackIndex = null;
            _selectedTrack = null;
            Album = null;
        }
    }

    private void PausePlaying()
    {
        if (_playingTrack == null)
            return;

        if (_player != null)
        {
            _player.Pause();
            if (!string.IsNullOrWhiteSpace(_playSessionId))
                _ = UpdatePlayStateAsync();
        }
    }

    /// <summary>
    /// Select track from album
    /// </summary>
    /// <param name="trackId">Id of the track</param>
    /// <param name="index"></param>
    public void SelectTrack(Guid trackId, int index)
    {
        var track = Tracks.FirstOrDefault(t => t.Id == trackId && t.Index == index);
        if (track == null) return;
        
        _selectedTrack = track;
        PlayerStateChanged(new PlayerStateArgs(PlayerState.Selected, Album, [.. Tracks], _selectedTrack));
    }

    /// <summary>
    /// Start playing track
    /// </summary>
    /// <param name="trackId">Id of the track. If not set uses first from the album tracks</param>
    /// <param name="index"></param>
    public async Task StartTrackAsync(Guid trackId, int index)
    {
        _cancellationTokenSource?.Cancel();
        _cancellationTokenSource?.Dispose();
        
        _cancellationTokenSource = new CancellationTokenSource();
        var cancellationToken = _cancellationTokenSource.Token;

        _startingTrack = trackId;
        _startingTrackIndex = index;
        PlayerStateChanged(new PlayerStateArgs(PlayerState.Starting) { SelectedTrackId = trackId });
        var track = Tracks.FirstOrDefault(t => t.Id == trackId && t.Index == index);

        try
        {
            // Null when trying to start from album details
            if (track == null)
            {
                PlayerStateChanged(new PlayerStateArgs(PlayerState.Loading));
                track = await _jellyTuneApiService.GetTrackAsync(trackId);
                _parentId = track.AlbumId;
                await OpenAlbumAsync(track.AlbumId, cancellationToken);
            }
            // Invalid id when trying to start from queue
            else if (Album == null || track.AlbumId != Album.Id)
            {
                await OpenAlbumWithoutTracksAsync(track.AlbumId, cancellationToken);
            }
        
            cancellationToken.ThrowIfCancellationRequested();
            if (_selectedTrack == null || (_selectedTrack.Id != trackId || _selectedTrack.Index != index))
            {
                SelectTrack(trackId, index);
            }
        
            await PlayTrackAsync(cancellationToken);
            PlayerStateChanged(new PlayerStateArgs(PlayerState.Playing, Album, [.. Tracks], _selectedTrack));
        }
        catch (OperationCanceledException)
        {
            PlayerStateChanged(new PlayerStateArgs(PlayerState.LoadedInfo, Album, [.. Tracks], _selectedTrack));
        }
    }

    /// <summary>
    /// Start active track
    /// </summary>
    /// <returns></returns>
    public Task StartTrackAsync()
    {
        return StartTrackAsync(_selectedTrack.Id, _selectedTrack.Index);
    }

    /// <summary>
    /// Check if we have next track to play
    /// </summary>
    /// <returns>True, if has</returns>
    public bool HasNextTrack()
    {
        var nextTrack = Tracks.Reverse().SkipWhile(t => t != _selectedTrack).Skip(1).FirstOrDefault();
        return nextTrack != null;
    }

    /// <summary>
    /// Check if we have previous track to play
    /// </summary>
    /// <returns>True, if has</returns>
    public bool HasPreviousTrack()
    {
        var previousTrack = Tracks.SkipWhile(t => t != _selectedTrack).Skip(1).FirstOrDefault();
        return previousTrack != null;
    }

    /// <summary>
    /// Start or pause playing track
    /// </summary>
    /// <returns></returns>
    public Task StartOrPauseTrackAsync()
    {
        if (IsPlaying())
        {
            PauseTrack();
            return Task.CompletedTask;
        }

        return StartTrackAsync(_selectedTrack.Id, _selectedTrack.Index);
    }

    /// <summary>
    /// Get current player state
    /// </summary>
    /// <returns></returns>
    public PlayerState GetPlaybackState()
    {
        if (IsPlaying())
            return PlayerState.Playing;
        if (IsPaused())
            return PlayerState.Paused;
        return PlayerState.Stopped;
    }

    /// <summary>
    /// Get volume of player. Null if muted
    /// </summary>
    /// <returns></returns>
    public double GetVolume()
    {
        return _player?.Volume ?? 100;
    }

    /// <summary>
    /// Get volume percent 0-100
    /// </summary>
    /// <returns></returns>
    public int GetVolumePercent()
    {
        var volume = GetVolume();
        return (int)Math.Round(volume * 100);
    }

    /// <summary>
    /// Set volume for player (0.0 - 1.0)
    /// </summary>
    /// <param name="volume"></param>
    public void SetVolume(double volume)
    {
        if (_player == null) return;

        _player.Volume = (float)volume;
        OnPlayerVolumeChanged?.Invoke(this, new PlayerVolumeArgs { Volume = _player.Volume, IsMuted = _player.Mute });
        
        if (_isWebSocketConnected)
            _ = UpdatePlayStateAsync();
    }

    /// <summary>
    /// Increase volume by 10%
    /// </summary>
    public void IncreaseVolumePercent()
    {
        var currentVolumePercent = GetVolumePercent();
        if (currentVolumePercent < 100)
        {
            var newVolumePercent = currentVolumePercent + 10;
            if (newVolumePercent > 100)
                newVolumePercent = 100;
            
            SetVolume(newVolumePercent);
        }
    }

    /// <summary>
    /// Decrease volume by 10%
    /// </summary>
    public void DecreaseVolumePercent()
    {
        var currentVolumePercent = GetVolumePercent();
        if (currentVolumePercent > 0)
        {
            var newVolumePercent = currentVolumePercent - 10;
            if (newVolumePercent < 0)
                newVolumePercent = 0;
            
            SetVolume(newVolumePercent);
        }
    }

    /// <summary>
    /// Set volume percent
    /// </summary>
    /// <param name="volume"></param>
    public void SetVolumePercent(int? volume)
    {
        if (_player == null && !volume.HasValue) return;

        var volumeNonPercent = ((double)volume.Value / 100);
        SetVolume(volumeNonPercent);
    }

    /// <summary>
    /// Is player muted
    /// </summary>
    /// <returns></returns>
    public bool IsMuted()
    {
        return _player?.Mute ?? false;
    }

    /// <summary>
    /// Set player mute state
    /// </summary>
    /// <param name="muted"></param>
    public void SetMuted(bool muted)
    {
        if (_player == null) return;
        
        _player.Mute = muted;
        
        OnPlayerVolumeChanged?.Invoke(this, new PlayerVolumeArgs { Volume = _player.Volume, IsMuted = _player.Mute });
        _ = UpdatePlayStateAsync();
    }

    private void UpdateIndex(Track[] tracks)
    {
        Tracks.Clear();
        AddTracks(tracks.Select((t, i) => { t.Index = i + 1; return t; }).ToList(), _parentId);
        OnTracksChanged?.Invoke(this, EventArgs.Empty);
    }
    
    /// <summary>
    /// Remove 
    /// </summary>
    /// <param name="trackId"></param>
    /// <param name="index"></param>
    public void RemoveTrack(Guid trackId, int index)
    {
        var tracks = Tracks.ToArray();
        var track = tracks.FirstOrDefault(t => t.Id == trackId && t.Index == index);

        tracks = tracks.Where(x => !ReferenceEquals(x, track)).ToArray();
        tracks = tracks.Reverse().ToArray();
        UpdateIndex(tracks);
    }

    /// <summary>
    /// Check track state. This will check without index
    /// </summary>
    /// <param name="trackId"></param>
    /// <returns></returns>
    public PlayerState GetTrackState(Guid trackId)
    {
        if (_playingTrack != null && _playingTrack.Id == trackId)
        {
            if (IsPlaying())
                return PlayerState.Playing;
            return PlayerState.Paused;
        }

        if (_selectedTrack != null && _selectedTrack.Id == trackId)
        {
            return PlayerState.Selected;
        }

        if (_startingTrack == trackId)
        {
            return PlayerState.Starting;
        }
        
        return PlayerState.None;
    }

    /// <summary>
    /// Add tracks to playlist
    /// </summary>
    /// <param name="trackIds"></param>
    /// <param name="parentId"></param>
    /// <param name="cancellationToken"></param>
    public async Task AddTracks(List<Guid> trackIds, Guid parentId, CancellationToken cancellationToken = default)
    {
        try
        {
            var tracks = await _jellyTuneApiService.GetTracksAsync(trackIds, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            
            Tracks.Clear();
            foreach (var track in tracks)
            {
                var newTrack = track.ShallowCopy();
                newTrack.Index = Tracks.Count;
                Tracks.Add(newTrack);
            }
            
            OnTracksChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (OperationCanceledException)
        {
            // A newer OpenAlbum call cancelled this one.
        }
    }

    /// <summary>
    /// Select first track in Tracks
    /// </summary>
    public void SelectTrack()
    {
        var selected = Tracks.LastOrDefault();
        if (selected != null)
            SelectTrack(selected.Id, selected.Index);
    }

    /// <summary>
    /// Get position in ticks
    /// </summary>
    /// <returns></returns>
    public long? GetPositionTicks()
    {
        if (_player?.Time == null) return null;
        return (long)((_player?.Time ?? 0f) * TimeSpan.TicksPerSecond);
    }

    /// <summary>
    /// Call playback update
    /// </summary>
    public async Task UpdatePlayStateAsync()
    {
        _updateCts?.Cancel();
        _updateCts?.Dispose();
        
        _updateCts = new CancellationTokenSource();
        var token = _updateCts.Token;

        var playback = new PlaybackInfo()
        {
            IsMuted = IsMuted(),
            IsPaused = IsPaused(),
            Position = GetPositionTicks(),
            PlaySessionId = _playSessionId,
            TrackId = _playingTrack?.Id,
            TrackIds = [.. Tracks.Select(t => t.Id)],
            Volume = GetVolumePercent()
        };
        
        await _jellyTuneApiService.UpdatePlaybackProgressAsync(playback, token);
    }

    /// <summary>
    /// Append tracks to playlist
    /// </summary>
    /// <param name="trackIds"></param>
    public async Task AppendTracksAsync(List<Guid> trackIds)
    {
        var tracks = await _jellyTuneApiService.GetTracksAsync(trackIds, CancellationToken.None);
        tracks.InsertRange(0, Tracks);
        UpdateIndex([.. tracks]);
        OnTracksChanged?.Invoke(this, EventArgs.Empty);
        _ = UpdatePlayStateAsync();
    }

    /// <summary>
    /// Insert tracks to playlist
    /// </summary>
    /// <param name="trackIds"></param>
    public async Task InsertTracksAsync(List<Guid> trackIds)
    {
        var tracks = await _jellyTuneApiService.GetTracksAsync(trackIds, CancellationToken.None);
        foreach (var newTrack in tracks.Select(track => track.ShallowCopy()))
        {
            newTrack.Index = Tracks.Count;
            Tracks.Add(newTrack);
        }
        
        OnTracksChanged?.Invoke(this, EventArgs.Empty);
        _ = UpdatePlayStateAsync();
    }

    /// <summary>
    /// Continue playing current track
    /// </summary>
    public void ResumeTrackAsync()
    {
        _player?.Play();

        if (!string.IsNullOrWhiteSpace(_playSessionId))
            _ = UpdatePlayStateAsync();
    }

    /// <summary>
    /// Set web socket state
    /// </summary>
    /// <param name="isConnected"></param>
    public void SetWebSocketStatus(bool isConnected)
    {
        _isWebSocketConnected = isConnected;
    }

    /// <summary>
    /// Set shuffle mode (Sorted/Shuffle)
    /// </summary>
    /// <param name="shuffle"></param>
    public void SetShuffleMode(bool shuffle)
    {
        if (shuffle)
            ShuffleTracks();
        else
            SortTracks();
    }

    /// <summary>
    /// Update indexes on tracks
    /// </summary>
    /// <param name="tracks"></param>
    /// <returns></returns>
    public IEnumerable<Track> GetUpdatedIndex(IEnumerable<Track> tracks)
    {
        return tracks.ToList().Select((t, i) => { t.Index = i + 1; return t; }).AsEnumerable();
    }

    /// <summary>
    /// Pause playing track
    /// </summary>
    public void PauseTrack()
    {
        if (_playingTrack != null)
        {
            PausePlaying();
            PlayerStateChanged(new PlayerStateArgs(PlayerState.Paused, Album, Tracks.ToList(), _selectedTrack));
        }
    }

    /// <summary>
    /// Seek currently playing/stopped track
    /// </summary>
    /// <param name="seconds"></param>
    public void SeekTrack(double seconds)
    {
        _player?.Seek(TimeSpan.FromSeconds(seconds));
        OnPlayerPositionChanged?.Invoke(this, new PlayerPositionArgs { Position = seconds });
        
        if (_isWebSocketConnected)
            _ = UpdatePlayStateAsync();
    }

    /// <summary>
    /// Stop playing started track
    /// </summary>
    public void StopTrack()
    {
        if (_playingTrack != null ||  _selectedTrack != null)
        {
            StopPlaying();
            PlayerStateChanged(new PlayerStateArgs(PlayerState.None, Album, Tracks.ToList(), _selectedTrack));
        }
    }

    /// <summary>
    /// Shuffle queue
    /// </summary>
    public void ShuffleTracks()
    {
        var tracks = Tracks.ToArray();
        Random.Shared.Shuffle(tracks);
        UpdateIndex(tracks);
    }

    /// <summary>
    /// Sort tracks in queue by number
    /// </summary>
    public void SortTracks()
    {
        var tracks = Tracks.ToArray();
        var ordered = tracks.OrderBy(t => t.Number).ToArray();
        UpdateIndex(ordered);
    }
    
    /// <summary>
    /// Check if playlist contains tracks
    /// </summary>
    /// <param name="countSelected">Default for checking if there are any tracks</param>
    /// <returns></returns>
    public bool HasTracks(bool countSelected = true)
    {
        if (countSelected)
        {
            return Tracks.Any();
        }

        if (Tracks.Count == 1)
            return _selectedTrack == null || Tracks.First().Id != _selectedTrack.Id;
        return true;
    }

    /// <summary>
    /// Select next track from album tracks
    /// </summary>
    public async Task NextTrackAsync()
    {
        if (_selectedTrack != null)
        {
            var isPlaying = IsPlayingTrack(_selectedTrack.Id, _selectedTrack.Index);
            var nextTrack = Tracks.Reverse().SkipWhile(t => t != _selectedTrack).Skip(1).FirstOrDefault();

            if (nextTrack == null)
            {
                StopTrack();
                return;
            }
            
            SelectTrack(nextTrack.Id, nextTrack.Index);
            PlayerStateChanged(new PlayerStateArgs(PlayerState.SkipNext, Album, Tracks.ToList(), _selectedTrack));

            if (isPlaying)
            {
                await StartTrackAsync(nextTrack.Id, nextTrack.Index);
            }
        }
    }

    /// <summary>
    /// Select previous track from album tracks
    /// </summary>
    public async Task PreviousTrackAsync()
    {
        if (_selectedTrack != null)
        {
            var isPlaying = IsPlayingTrack(_selectedTrack.Id, _selectedTrack.Index);
            var previousTrack = Tracks.SkipWhile(t => t != _selectedTrack).Skip(1).FirstOrDefault();
            
            if (previousTrack == null) return;
            
            SelectTrack(previousTrack.Id, previousTrack.Index);
            PlayerStateChanged(new PlayerStateArgs(PlayerState.SkipPrevious, Album, Tracks.ToList(), _selectedTrack));
            
            if (isPlaying)
            {
                await StartTrackAsync(previousTrack.Id, previousTrack.Index);
            }
        }
    }

    /// <summary>
    /// Check if track is selected or is selected with input guid
    /// </summary>
    /// <param name="trackId">Id of the track</param>
    /// <returns>True if is selected track</returns>
    public bool IsSelectedTrack(Guid? trackId)
    {
        if (!trackId.HasValue)
            return _selectedTrack != null;
        
        return _selectedTrack != null && _selectedTrack.Id == trackId;
    }
    
    /// <summary>
    /// Get currently selected track id
    /// </summary>
    /// <returns>Selected track id. Null if not found</returns>
    public Guid? GetSelectedTrackId()
    {
        return _selectedTrack?.Id;
    }
    
    /// <summary>
    /// Get currently selected track 
    /// </summary>
    /// <returns>Selected track. Null if not found</returns>
    public Track? GetSelectedTrack()
    {
        return _selectedTrack;
    }

    /// <summary>
    /// Get currently selected album
    /// </summary>
    /// <returns>Selected album. Null if not found</returns>
    public Album? GetSelectedAlbum()
    {
        return Album;
    }

    /// <summary>
    /// Get current play queue
    /// </summary>
    /// <returns></returns>
    public List<Track> GetTracks()
    {
        return [.. Tracks];
    }

    /// <summary>
    /// Add single track to play queue
    /// </summary>
    /// <param name="track"></param>
    public int AddTrack(Track track)
    {
        var newTrack = track.ShallowCopy();
        newTrack.Index = Tracks.Count;
        Tracks.Add(newTrack);
        _playerSource = PlayerSource.Custom;
        OnPlayerStateChanged?.Invoke(this, new PlayerStateArgs(PlayerState.LoadedInfo, Album, Tracks.ToList(), _selectedTrack));
        return newTrack.Index;
    }

    /// <summary>
    /// Add more tracks to play queue
    /// </summary>
    /// <param name="tracks"></param>
    /// <param name="parentId"></param>
    public void AddTracks(List<Track> tracks, Guid parentId)
    {
        _parentId = parentId;
        foreach (var track in tracks)
            Tracks.Add(track);
    }

    /// <summary>
    /// Clear full queue
    /// </summary>
    public void ClearTracks()
    {
        Tracks.Clear();
    }

    /// <summary>
    /// Get input track state
    /// </summary>
    /// <param name="trackId"></param>
    /// <param name="index"></param>
    /// <returns></returns>
    public PlayerState GetTrackState(Guid trackId, int index, PlayerSource source)
    {
        if (_playingTrack != null && _playingTrack.Id == trackId && _playingTrack.Index == index)
        {
            if (IsPlaying())
                return PlayerState.Playing;
            return PlayerState.Paused;
        }

        if (_selectedTrack != null && _selectedTrack.Id == trackId && _selectedTrack.Index == index)
        {
            return PlayerState.Selected;
        }

        if (_startingTrack == trackId && _startingTrackIndex == index)
        {
            return PlayerState.Starting;
        }
        
        return PlayerState.None;
    }

    /// <summary>
    /// Check if player is playing something
    /// </summary>
    /// <returns></returns>
    public bool IsPlaying()
    {
        return _player is { State: PlaybackState.Playing };
    }

    /// <summary>
    /// Check if player is paused
    /// </summary>
    /// <returns></returns>
    public bool IsPaused()
    {
        return _player is { State: PlaybackState.Paused };
    }

    /// <summary>
    /// Check if trackId is playing
    /// </summary>
    /// <param name="trackId">Id of the track. If null, then checks if any track is playing</param>
    /// <param name="index"></param>
    /// <param name="albumId">Id of the album if we want to check against that too</param>
    /// <returns>True if is playing</returns>
    public bool IsPlayingTrack(Guid trackId, int index, Guid? albumId = null)
    {
        if (_playingTrack != null)
        {
            if (_playingTrack.Id == trackId && _playingTrack.Index == index)
            {
                // Album id has value. Check against that too
                if (albumId.HasValue)
                {
                    return Album != null && Album.Id == albumId;
                }
                
                return true;
            }
        }
        
        return false;
    }
    
    /// <summary>
    /// Get album artwork if available
    /// </summary>
    /// <returns>Artwork, null if none found</returns>
    public byte[]? GetArtwork()
    {
        return Artwork;
    }

    public void Dispose()
    {
        if (_player != null)
        {
            _player.PlaybackEnded -= playerOnPlaybackEnded;
            _player.Stop();
            _player.Dispose();
            _player = null;
        }

        _playTimer?.Close();
        _playTimer?.Dispose();
        _device?.Stop();
        _device?.Dispose();
        _engine.Dispose();
    }

    private async void playerOnPlaybackEnded(object? sender, EventArgs args)
    {
        await OnPlaybackEnded();
    }
}