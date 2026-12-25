using Jellyfin.Sdk;
using Jellyfin.Sdk.Generated.Audio.Item.Universal;
using Jellyfin.Sdk.Generated.Models;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Models;
using CollectionType = JellyTune.Shared.Enums.CollectionType;
using PlayCommand = Jellyfin.Sdk.Generated.Sessions.Item.Playing.PlayCommand;

namespace JellyTune.Shared.Services;

public class JellyTuneApiService : IJellyTuneApiService, IDisposable
{
    private readonly IConfigurationService _configurationService;
    private readonly JellyfinSdkSettings _sdkClientSettings;
    private readonly JellyfinApiClient _jellyfinApiClient;

    private readonly int _searchCount = 30;
    private GeneralCommandType[] _commandTypes = [GeneralCommandType.Play, GeneralCommandType.PlayState, GeneralCommandType.Unmute, GeneralCommandType.Mute, GeneralCommandType.VolumeDown, GeneralCommandType.VolumeUp, GeneralCommandType.SetVolume ];
    private Guid? _collectionId;
    private string? _sessionId;
    private Guid? _userId;
    private readonly bool _canSeek = true;
    
    public JellyTuneApiService(IConfigurationService configurationService, JellyfinSdkSettings sdkClientSettings, JellyfinApiClient jellyfinApiClient)
    {
        _configurationService = configurationService;
        _sdkClientSettings = sdkClientSettings;
        _jellyfinApiClient = jellyfinApiClient;
    }
    
    public void Dispose()
    {
        _jellyfinApiClient.Dispose();
    }

    /// <summary>
    /// Set jellyfin api url
    /// </summary>
    /// <param name="serverUrl"></param>
    public bool SetServer(string serverUrl)
    {
        try
        {
            _sdkClientSettings.SetServerUrl(serverUrl);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Set active collection id. Used example when fetching albums or searching
    /// </summary>
    /// <param name="collectionId"></param>
    public void SetCollectionId(Guid collectionId)
    {
        _collectionId = collectionId;
    }

    /// <summary>
    /// Get selected collection id
    /// </summary>
    /// <returns></returns>
    public Guid? GetCollectionId()
    {
        return _collectionId;
    }

    /// <summary>
    /// Check if server we are trying to connect is valid server
    /// </summary>
    /// <param name="serverUrl"></param>
    /// <returns>Return true if connection was success and server is valid jellyfin server</returns>
    public async Task<bool> CheckServerAsync(string serverUrl)
    {
        using var http = new HttpClient();
        http.Timeout = TimeSpan.FromSeconds(3);
        Console.WriteLine($"Connecting: {serverUrl}");
        
        try
        {
            using var response = await http.GetAsync(serverUrl);
            var available = response.IsSuccessStatusCode;
            if (!available)
            {
                Console.WriteLine($"No connection to: {serverUrl}");
                return false;
            };
        }
        catch (HttpRequestException e)
        {
            Console.WriteLine($"HttpRequestException: {e.Message}");
            Console.WriteLine(e.StackTrace);
            return false;
        }
        catch (TaskCanceledException e)
        {
            Console.WriteLine($"TaskCanceledException: {e.Message}");
            Console.WriteLine(e.StackTrace);
            return false;
        }
        
        Console.WriteLine("Connection success!");
        
        try
        {
            Console.WriteLine($"Checking Jellyfin server (at least version {_configurationService.ApplicationInfo.JellyFinVersion})");
            _sdkClientSettings.SetServerUrl(serverUrl);
            var info = await _jellyfinApiClient.System.Info.Public.GetAsync()
                .ConfigureAwait(true);

            Console.WriteLine(info != null
                ? "Connection to Jellyfin server success"
                : "Could not fetch public system info");

            return info != null;
        }
        catch (Exception e)
        {
            Console.WriteLine("Not a valid jellyfin server");
            Console.WriteLine(e.StackTrace);
            return false;
        }
    }

    /// <summary>
    /// Login to server with username/password
    /// </summary>
    /// <param name="username"></param>
    /// <param name="password"></param>
    /// <returns>Return true if success</returns>
    public async Task<bool> LoginAsync(string username, string password)
    {
        try
        {
            var authenticationResult = await _jellyfinApiClient.Users.AuthenticateByName.PostAsync(
                new AuthenticateUserByName
                {
                    Username = username,
                    Pw = password
                }).ConfigureAwait(false);
            
            if (authenticationResult != null)
            {
                _sessionId = authenticationResult.SessionInfo?.Id;
                _userId = authenticationResult.User?.Id;
                _sdkClientSettings.SetAccessToken(authenticationResult.AccessToken);
                return true;
            }

            return false;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// Request library rescan from client
    /// </summary>
    /// <returns></returns>
    public async Task RequestLibraryRescanAsync()
    {
        await _jellyfinApiClient.Library.Refresh.PostAsync();
    }

    /// <summary>
    /// Search available albums by search criteria
    /// </summary>
    /// <param name="value"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<Search>> SearchAlbumAsync(string value, CancellationToken cancellationToken = default)
    {
        var searchResults = new List<Search>();

        var queryResult = await _jellyfinApiClient.Items.GetAsync(configuration =>
        {
            configuration.QueryParameters.ParentId = _collectionId;
            configuration.QueryParameters.Limit = _searchCount;
            configuration.QueryParameters.Fields = [ItemFields.SortName];
            configuration.QueryParameters.Recursive = true;
            configuration.QueryParameters.IsMissing = false;
            configuration.QueryParameters.ImageTypeLimit = 1;
            configuration.QueryParameters.EnableTotalRecordCount = false;
            configuration.QueryParameters.SearchTerm = value;
            configuration.QueryParameters.IncludeItemTypes = [ BaseItemKind.MusicAlbum ];
        }, cancellationToken).ConfigureAwait(false);

        if (queryResult != null ? queryResult.Items == null : true)
            return searchResults;
        
        foreach (var baseItem in queryResult.Items)
        {
            if (baseItem.Id == null)
                continue;

            var album = new Search
            {
                Id = baseItem.Id.GetValueOrDefault(),
                Type = SearchType.Album,
                ArtistName = baseItem.AlbumArtist ?? string.Empty,
                AlbumName = baseItem.Name ?? string.Empty,
                AlbumId = baseItem.Id.GetValueOrDefault(),
                HasArtwork = baseItem.ImageTags != null ? baseItem.ImageTags.AdditionalData.ContainsKey(ImageType.Primary.ToString()) : false
            };
            
            searchResults.Add(album);
        }
        
        return searchResults;
    }

    /// <summary>
    /// Search available artist by search criteria
    /// </summary>
    /// <param name="value"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<Search>> SearchArtistAlbumsAsync(string value, CancellationToken cancellationToken = default)
    {
        var searchResults = new List<Search>();
        var queryResult = await _jellyfinApiClient.Artists.GetAsync(configuration =>
        {
            configuration.QueryParameters.Limit = _searchCount;
            configuration.QueryParameters.Fields = [ItemFields.SortName];
            configuration.QueryParameters.ImageTypeLimit = 1;
            configuration.QueryParameters.SearchTerm = value;
        }, cancellationToken).ConfigureAwait(false);
        
        if ((queryResult != null ? queryResult.Items == null : true) || queryResult.Items.Count == 0)
            return searchResults;

        var artistIds = queryResult.Items.Select(i => i.Id).ToArray();
        
        var queryResult2 = await _jellyfinApiClient.Items.GetAsync(configuration =>
           {
               configuration.QueryParameters.ParentId = _collectionId;
               configuration.QueryParameters.AlbumArtistIds = artistIds;
               configuration.QueryParameters.Limit = _searchCount;
               configuration.QueryParameters.Fields = [ItemFields.SortName];
               configuration.QueryParameters.Recursive = true;
               configuration.QueryParameters.IsMissing = false;
               configuration.QueryParameters.ImageTypeLimit = 1;
               configuration.QueryParameters.EnableTotalRecordCount = false;
               configuration.QueryParameters.IncludeItemTypes = [ BaseItemKind.MusicAlbum ];
           }, cancellationToken).ConfigureAwait(false);
        
        if (queryResult2 != null ? queryResult2.Items == null : true)
            return searchResults;

        foreach (var baseItem in queryResult2.Items)
        {
            if (baseItem.Id == null)
                continue;

            var album = new Search
            {
                Id = baseItem.Id.GetValueOrDefault(),
                Type = SearchType.Artist,
                ArtistName = baseItem.AlbumArtist ?? string.Empty,
                AlbumName = baseItem.Name ?? string.Empty,
                AlbumId = baseItem.Id.GetValueOrDefault(),
                HasArtwork = baseItem.ImageTags != null ? baseItem.ImageTags.AdditionalData.ContainsKey(ImageType.Primary.ToString()) : false
            };
            
            searchResults.Add(album);
        }
        
        return searchResults;
    }

    /// <summary>
    /// Search available tracks by search criteria
    /// </summary>
    /// <param name="value"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<Search>> SearchTrackAsync(string value, CancellationToken cancellationToken = default)
    {
        var searchResults = new List<Search>();

        var queryResult = await _jellyfinApiClient.Items.GetAsync(configuration =>
        {
            configuration.QueryParameters.ParentId = _collectionId;
            configuration.QueryParameters.Limit = _searchCount;
            configuration.QueryParameters.Fields = [ItemFields.SortName, ItemFields.PrimaryImageAspectRatio, ItemFields.CanDelete, ItemFields.MediaSourceCount ];
            configuration.QueryParameters.Recursive = true;
            configuration.QueryParameters.IsMissing = false;
            configuration.QueryParameters.ImageTypeLimit = 1;
            configuration.QueryParameters.EnableTotalRecordCount = false;
            configuration.QueryParameters.SearchTerm = value;
            configuration.QueryParameters.IncludeItemTypes = [ BaseItemKind.Audio ];
        }, cancellationToken).ConfigureAwait(false);
        
        if (queryResult != null ? queryResult.Items == null : true)
            return searchResults;
        
        foreach (var baseItem in queryResult.Items)
        {
            if (baseItem.Id == null || baseItem.Name == null || baseItem.AlbumArtist == null)
                continue;

            var track = new Search
            {
                Id = baseItem.Id.GetValueOrDefault(),
                Type = SearchType.Track,
                ArtistName = baseItem.AlbumArtist ?? string.Empty,
                AlbumName = baseItem.Album ?? string.Empty,
                TrackName = baseItem.Name ?? string.Empty,
                AlbumId = baseItem.AlbumId.GetValueOrDefault(),
                HasArtwork = !string.IsNullOrWhiteSpace(baseItem.AlbumPrimaryImageTag)
            };
            
            searchResults.Add(track);
        }
        
        return searchResults;
    }

    /// <summary>
    /// Get all available collections
    /// </summary>
    /// <param name="type"></param>
    /// <returns></returns>
    public async Task<List<Collection>> GetCollectionsAsync(CollectionType type)
    {
        var collectionResult = new List<Collection>();
        var queryResult = await _jellyfinApiClient.Items.GetAsync().ConfigureAwait(false);

        if (queryResult != null ? queryResult.Items == null : true) return collectionResult;

        var collectionType = type == CollectionType.Audio
            ? BaseItemDto_CollectionType.Music
            : BaseItemDto_CollectionType.Playlists;
        
        foreach (var baseItem in queryResult.Items.Where(i => i.CollectionType == collectionType))
        {
            if (baseItem.CollectionType == null || baseItem.Id == null || baseItem.Name == null)
                continue;
            
            collectionResult.Add(new Collection
            {
                Id = baseItem.Id.Value,
                Name = baseItem.Name
            });
        }

        return collectionResult;
    }

    /// <summary>
    /// Get all available artists/albums from collection
    /// </summary>
    /// <returns></returns>
    public async Task<List<Album>> GetArtistsAndAlbumsAsync()
    {
        var albumResult = new List<Album>();
        var queryResult = await _jellyfinApiClient.Items.GetAsync(configuration =>
        {
            configuration.QueryParameters.StartIndex = 0;
            configuration.QueryParameters.Limit = int.MaxValue;
            configuration.QueryParameters.Recursive = true;
            configuration.QueryParameters.Fields = [ItemFields.PrimaryImageAspectRatio, ItemFields.SortName];
            configuration.QueryParameters.ParentId = _collectionId;
            configuration.QueryParameters.IncludeItemTypes = [ BaseItemKind.MusicAlbum ];
        }).ConfigureAwait(false);

        if (queryResult != null ? queryResult.Items == null : true)
            return albumResult;

        foreach (var baseItem in queryResult.Items)
        {
            if (baseItem.Id == null || baseItem.Name == null || baseItem.AlbumArtist == null)
                continue;

            albumResult.Add(new Album
            {
                Id = baseItem.Id.Value,
                Artist = baseItem.AlbumArtist,
                Name = baseItem.Name,
                ArtistId = baseItem.AlbumArtists != null ? baseItem.AlbumArtists.FirstOrDefault() != null ? baseItem.AlbumArtists.FirstOrDefault()?.Id != null ? baseItem.AlbumArtists.FirstOrDefault()?.Id : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null,
                Year = baseItem.ProductionYear,
                Runtime = baseItem.RunTimeTicks.HasValue ? new TimeSpan(baseItem.RunTimeTicks.Value) : null,
                HasArtwork = baseItem.ImageTags != null ? baseItem.ImageTags.AdditionalData.ContainsKey(ImageType.Primary.ToString()) : false
            });
        }

        return albumResult.OrderBy(a => a.Name).ToList();
    }

    /// <summary>
    /// Get single album
    /// </summary>
    /// <param name="albumId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    public async Task<Album> GetAlbumAsync(Guid albumId, CancellationToken token)
    {
        var baseItem = await _jellyfinApiClient.Items[albumId].GetAsync(cancellationToken: token).ConfigureAwait(false);

        if (baseItem == null)
            throw new ArgumentException($"No album found with id {albumId}");
        
        var albumResult = new Album
        {
            Id = baseItem.Id.GetValueOrDefault(),
            Artist = baseItem.AlbumArtist ?? string.Empty,
            ArtistId = baseItem.AlbumArtists != null ? baseItem.AlbumArtists.FirstOrDefault() != null ? baseItem.AlbumArtists.FirstOrDefault()?.Id != null ? baseItem.AlbumArtists.FirstOrDefault()?.Id : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null,
            Name = baseItem.Name ?? string.Empty,
            Year = baseItem.ProductionYear,
            Runtime = baseItem.RunTimeTicks != null ? new TimeSpan(baseItem.RunTimeTicks.Value) : null,
            HasArtwork = baseItem.ImageTags != null && baseItem.ImageTags.AdditionalData.ContainsKey(nameof(ImageType.Primary))
        };
        
        return albumResult;
    }

    /// <summary>
    /// Get all tracks from album
    /// </summary>
    /// <param name="albumId"></param>
    /// <param name="token"></param>
    /// <returns></returns>
    public async Task<List<Track>> GetTracksAsync(Guid albumId, CancellationToken token)
    {
        var trackResult = new List<Track>();
        var queryResult = await _jellyfinApiClient.Items.GetAsync(configuration =>
        {
            configuration.QueryParameters.Fields = [ItemFields.SortName];
            configuration.QueryParameters.ParentId = albumId;
        }, token).ConfigureAwait(false);

        if (queryResult?.Items == null)
            return trackResult;
        
        foreach (var baseItem in queryResult.Items)
        {
            if (baseItem.Id == null || baseItem.Name == null || !baseItem.IndexNumber.HasValue || !baseItem.AlbumId.HasValue)
                continue;

            trackResult.Add(new Track
            {
                Id = baseItem.Id.GetValueOrDefault(),
                Number = baseItem.IndexNumber ?? 0,
                Index = baseItem.IndexNumber.Value, // null is checked
                Name = baseItem.Name,
                Artist = baseItem.AlbumArtist ?? string.Empty,
                Album = baseItem.Album ?? string.Empty,
                RunTime = baseItem.RunTimeTicks.HasValue ? TimeSpan.FromTicks(baseItem.RunTimeTicks.Value) : TimeSpan.Zero,
                AlbumId = baseItem.AlbumId.Value,
                HasArtwork = !string.IsNullOrWhiteSpace(baseItem.AlbumPrimaryImageTag),
                HasLyrics = baseItem.HasLyrics ?? false,
                Container =  baseItem.Container ?? "mp3",
                IsFavorite = baseItem.UserData?.IsFavorite ?? false,
            });
        }
        
        return trackResult.OrderBy(t => t.Number).ToList();
    }

    /// <summary>
    /// Get specific tracks with ids
    /// </summary>
    /// <param name="albumIds"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<Download>> GetDownloadsAsync(IEnumerable<Guid> albumIds,
        CancellationToken cancellationToken = default)
    {
        var queryResult = await _jellyfinApiClient.Items.GetAsync(configuration =>
        {
            configuration.QueryParameters.Fields = [ItemFields.SortName];
            configuration.QueryParameters.Ids = [.. albumIds];
        }, cancellationToken).ConfigureAwait(false);

        if (queryResult?.Items == null)
            return [];
        
        var downloads = new List<Download>();
        foreach (var baseItem in queryResult.Items)
        {
            if (baseItem.Id == null || baseItem.Name == null)
                continue;

            // Item is album type
            if (baseItem.Type == BaseItemDto_Type.MusicAlbum)
            {
                var download = new Download()
                {
                    Id = baseItem.Id.GetValueOrDefault(),
                    Name = baseItem.Name ?? string.Empty,
                    Type = DownloadType.Album,
                };
                
                downloads.Add(download);
            }
            else
            {
                var download = new Download()
                {
                    Id = baseItem.Id ?? throw new Exception("No playlist id found"),
                    Name = baseItem.Name ?? string.Empty,
                    Type = DownloadType.Playlist,
                };
                
                downloads.Add(download);
            }
        }
        
        return downloads;
    }

    /// <summary>
    /// Get single track
    /// </summary>
    /// <param name="trackId"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    public async Task<Track> GetTrackAsync(Guid trackId)
    {
        var baseItem = await _jellyfinApiClient.Items[trackId].GetAsync().ConfigureAwait(false);
        
        if (baseItem == null)
            throw new ArgumentException($"No track found with id {trackId}");
        
        if (baseItem.Id == null || baseItem.Name == null && !baseItem.IndexNumber.HasValue || !baseItem.AlbumId.HasValue)
            throw new ArgumentException($"Missing required data from track id {trackId}");
        
        var trackResult = new Track
        {
            Id = baseItem.Id.GetValueOrDefault(),
            Number = baseItem.IndexNumber ?? 0,
            Index = baseItem.IndexNumber.Value,
            Name = baseItem.Name,
            Artist = baseItem.AlbumArtist ?? string.Empty,
            Album = baseItem.Album ?? string.Empty,
            RunTime = baseItem.RunTimeTicks.HasValue ? TimeSpan.FromTicks(baseItem.RunTimeTicks.Value) : TimeSpan.Zero,
            AlbumId = baseItem.AlbumId.Value,
            HasArtwork = !string.IsNullOrWhiteSpace(baseItem.AlbumPrimaryImageTag),
            HasLyrics = baseItem.HasLyrics ?? false,
            Container =  baseItem.Container ?? "mp3",
            IsFavorite = baseItem.UserData?.IsFavorite ?? false,
        };
        
        return trackResult;
    }

    /// <summary>
    /// Download album art
    /// </summary>
    /// <param name="albumId"></param>
    /// <param name="size"></param>
    /// <param name="blur"></param>
    /// <returns></returns>
    public async Task<byte[]?> GetPrimaryArtAsync(Guid albumId, int? size = 200, bool blur = false)
    {
        try
        {
            await using var stream = await _jellyfinApiClient.Items[albumId].Images[ImageType.Primary.ToString()].GetAsync(configuration =>
            {
                configuration.QueryParameters.Height = size;
                configuration.QueryParameters.Width = size;
                configuration.QueryParameters.Blur = blur ? 20 : null;
            }).ConfigureAwait(false);
            
            if (stream == null)
                return null;
        
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms);
            return ms.ToArray();
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>
    /// Get track lyrics
    /// </summary>
    /// <param name="trackId"></param>
    /// <returns></returns>
    public async Task<List<LyricItem>> GetTrackLyricsAsync(Guid trackId)
    {
        var result = new List<LyricItem>();
        var lyrics = await _jellyfinApiClient.Audio[trackId].Lyrics.GetAsync().ConfigureAwait(true);
        
        if (lyrics?.Lyrics == null)
            return result;
        
        foreach (var lyricRow in lyrics.Lyrics)
        {
            if (lyricRow.Text != null)
            {
                result.Add(new LyricItem
                {
                    StartTime = lyricRow.Start.HasValue ? TimeSpan.FromTicks(lyricRow.Start.Value) : null,
                    Text = lyricRow.Text,
                });
            }
        }
        
        return result;
    }
    
    /// <summary>
    /// Get audio stream for playing
    /// </summary>
    /// <param name="trackId"></param>
    /// <returns></returns>
    public async Task<Stream?> GetAudioStreamAsync(Guid trackId)
    {
        return await _jellyfinApiClient.Items[trackId].Download.GetAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Get single playlist
    /// </summary>
    /// <param name="playlistId"></param>
    /// <returns></returns>
    public async Task<Playlist> GetPlaylistAsync(Guid playlistId)
    {
        var baseItem = await _jellyfinApiClient.Items[playlistId].GetAsync();
        if (baseItem == null) throw new Exception("No playlist found");
        
        TimeSpan? duration = baseItem.RunTimeTicks.HasValue ? TimeSpan.FromTicks(baseItem.RunTimeTicks.Value) : null;
        
        var playlist = new Playlist
        {
            Id = baseItem.Id ?? throw new Exception("No playlist id found"),
            Name = baseItem.Name ?? string.Empty,
            Duration = duration,
            TrackCount = baseItem.ChildCount ?? 0,
            HasArtwork = baseItem.ImageTags != null && baseItem.ImageTags.AdditionalData.ContainsKey(nameof(ImageType.Primary))
        };
        
        return playlist;
    }

    /// <summary>
    /// Get available tracks from playlist
    /// </summary>
    /// <param name="playlistId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<Track>> GetPlaylistTracksAsync(Guid playlistId, CancellationToken cancellationToken = default)
    {
        var trackResult = new List<Track>();

        var queryResult = await _jellyfinApiClient.Playlists[playlistId].Items.GetAsync(configuration =>
        {
            configuration.QueryParameters.Fields = [ItemFields.SortName];
        }, cancellationToken).ConfigureAwait(false);

        if (queryResult != null ? queryResult.Items == null : true)
            return trackResult;

        for (var index = 0; index < queryResult.Items.Count; index++)
        {
            var baseItem = queryResult.Items[index];
            if (baseItem.Id == null || baseItem.Name == null && !baseItem.IndexNumber.HasValue ||
                !baseItem.AlbumId.HasValue)
                continue;

            trackResult.Add(new Track
            {
                Id = baseItem.Id.GetValueOrDefault(),
                Number = baseItem.IndexNumber ?? 0,
                Index = index,
                Name = baseItem.Name,
                Artist = baseItem.AlbumArtist ?? string.Empty,
                Album = baseItem.Album ?? string.Empty,
                RunTime = baseItem.RunTimeTicks.HasValue
                    ? TimeSpan.FromTicks(baseItem.RunTimeTicks.Value)
                    : TimeSpan.Zero,
                AlbumId = baseItem.AlbumId.Value,
                HasArtwork = !string.IsNullOrWhiteSpace(baseItem.AlbumPrimaryImageTag),
                HasLyrics = baseItem.HasLyrics != null && baseItem.HasLyrics.Value,
                Container =  baseItem.Container ?? "mp3",
                IsFavorite = baseItem.UserData?.IsFavorite ?? false,
            });
        }

        return cancellationToken.IsCancellationRequested ? new List<Track>() : trackResult;
    }

    /// <summary>
    /// Get url for audio streaming
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="trackId"></param>
    /// <param name="position"></param>
    /// <returns></returns>
    public string GetAudioStreamUrl(string sessionId, Guid trackId, int? position)
    {
        long? ticks = position.HasValue ? TimeSpan.FromMilliseconds(position.Value).Ticks : null;

        var information = _jellyfinApiClient.Audio[trackId].Universal.ToGetRequestInformation(configuration =>
        {
            configuration.QueryParameters.TranscodingContainer = "mp4";
            configuration.QueryParameters.TranscodingProtocol = MediaStreamProtocol.Hls;
            configuration.QueryParameters.AudioCodec = "aac";
            configuration.QueryParameters.Container = ["opus", "webm|opus", "mp3", "aac", "m4a|aac", "m4b|aac", "flac", "wav", "ogg", "mp4", "flac"];
            configuration.QueryParameters.EnableAudioVbrEncoding = true;
            configuration.QueryParameters.EnableRedirection = false;
            configuration.QueryParameters.EnableRemoteMedia = true;
            configuration.QueryParameters.UserId = _userId;
            configuration.QueryParameters.StartTimeTicks = ticks;
        });

        // PlaySessionId is part of the api, but not updated to library
        var url = _jellyfinApiClient.BuildUri(information);
        return $"{url}&api_key={_sdkClientSettings.AccessToken}&ApiKey={_sdkClientSettings.AccessToken}&PlaySessionId={sessionId}";
    }

    /// <summary>
    /// Get playback session id
    /// </summary>
    /// <returns></returns>
    public async Task<string?> GetPlaySessionAsync()
    {
        var deviceId = _configurationService.Get().DeviceId;
        var result = await _jellyfinApiClient.Sessions.GetAsync(configuration =>
        {
            configuration.QueryParameters.DeviceId = $"jellytune-{deviceId}";
        });

        if (result == null || result.Count < 1) return null;
        return result[0].Id;
    }

    /// <summary>
    /// Send server information about starting playback
    /// </summary>
    /// <param name="trackId"></param>
    /// <param name="queue"></param>
    public async Task<string?> StartPlaySessionAsync(Guid trackId, List<Track> queue)
    {
        var body1 = new PlaybackInfoDto
        {
            UserId = _userId,
            StartTimeTicks = TimeSpan.FromSeconds(0).Ticks,
            AllowAudioStreamCopy = true,
            EnableTranscoding = true,
        };
        
        var result = await _jellyfinApiClient.Items[trackId].PlaybackInfo.PostAsync(body1).ConfigureAwait(true);
        
        if (result == null)
            throw new Exception("Could not get PlaySessionId");
        
        await _jellyfinApiClient.Sessions[result.PlaySessionId].Playing.PostAsync(request =>
        {
            request.QueryParameters.PlayCommand = PlayCommand.PlayNow;
            request.QueryParameters.ItemIds = [.. queue.Select(q => q.Id).ToArray()];
        });
        
        return result.PlaySessionId;
    }
    
    /// <summary>
    /// Get available playlists
    /// </summary>
    /// <param name="collectionId"></param>
    /// <returns></returns>
    public async Task<List<Playlist>> GetPlaylistsAsync(Guid collectionId)
    {
        var playlistResults = new  List<Playlist>();
        
        var queryResult = await _jellyfinApiClient.Items.GetAsync(configuration =>
        {
            configuration.QueryParameters.ParentId = collectionId;
            configuration.QueryParameters.Fields = [ItemFields.SortName, ItemFields.ChildCount ];
            configuration.QueryParameters.Recursive = true;
        }).ConfigureAwait(false);
        
        if (queryResult != null ? queryResult.Items == null : true)
            return playlistResults;
        
        foreach (var baseItem in queryResult.Items)
        {
            if (baseItem.Id == null)
                continue;

            TimeSpan? duration = baseItem.RunTimeTicks.HasValue ? TimeSpan.FromTicks(baseItem.RunTimeTicks.Value) : null;
            
            var playlist = new Playlist
            {
                Id = baseItem.Id.Value,
                Name = baseItem.Name ?? string.Empty,
                Duration = duration,
                TrackCount = baseItem.ChildCount ?? 0,
                HasArtwork = baseItem.ImageTags != null ? baseItem.ImageTags.AdditionalData.ContainsKey(ImageType.Primary.ToString()) : false
            };
            
            playlistResults.Add(playlist);
        }

        return playlistResults;
    }

    /// <summary>
    /// Get url for primary art
    /// </summary>
    /// <param name="id"></param>
    /// <returns></returns>
    public Uri GetPrimaryArtUrl(Guid id)
    {
        var information = _jellyfinApiClient.Items[id].Images[nameof(ImageType.Primary)]
            .ToGetRequestInformation(configuration =>
            {
                configuration.QueryParameters.Height = 200;
                configuration.QueryParameters.Width = 200;
            });
        
        return _jellyfinApiClient.BuildUri(information);
    }

    /// <summary>
    /// Get artist albums
    /// </summary>
    /// <param name="artistId"></param>
    /// <param name="excludeAbumIds"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<Album>> GetArtistAlbumsAsync(Guid artistId, Guid?[]? excludeAbumIds,
        CancellationToken cancellationToken)
    {
        var albumsResult = new List<Album>();

        var excluded = new List<Guid?>();

        if (excludeAbumIds != null)
            excluded.AddRange(excludeAbumIds);
        
        var queryResult2 = await _jellyfinApiClient.Items.GetAsync(configuration =>
        {
            configuration.QueryParameters.StartIndex = 0;
            configuration.QueryParameters.Limit = int.MaxValue;
            configuration.QueryParameters.Recursive = true;
            configuration.QueryParameters.ExcludeItemIds = excluded.ToArray();
            configuration.QueryParameters.Fields = [ItemFields.PrimaryImageAspectRatio, ItemFields.SortName];
            configuration.QueryParameters.AlbumArtistIds = [artistId];
            configuration.QueryParameters.IncludeItemTypes = [ BaseItemKind.MusicAlbum ];
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
        
        if (queryResult2 == null || queryResult2.Items == null)
            return albumsResult;

        foreach (var baseItem in queryResult2.Items)
        {
            if (baseItem.Id == null || baseItem.Name == null || baseItem.AlbumArtist == null)
                continue;

            albumsResult.Add(new Album
            {
                Id = baseItem.Id.Value,
                Artist = baseItem.AlbumArtist,
                ArtistId = baseItem.AlbumArtists != null ? baseItem.AlbumArtists.FirstOrDefault() != null ? baseItem.AlbumArtists.FirstOrDefault()?.Id != null ? baseItem.AlbumArtists.FirstOrDefault()?.Id : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null : null : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null,
                Name = baseItem.Name,
                Year = baseItem.ProductionYear,
                Runtime = baseItem.RunTimeTicks.HasValue ? new TimeSpan(baseItem.RunTimeTicks.Value) : null,
                HasArtwork = baseItem.ImageTags != null ? baseItem.ImageTags.AdditionalData.ContainsKey(ImageType.Primary.ToString()) : false
            });
        }

        return albumsResult.OrderBy(a => a.Year).ToList();
    }

    /// <summary>
    /// Get artist
    /// </summary>
    /// <param name="artistId"></param>
    /// <returns></returns>
    public async Task<Artist?> GetArtistAsync(Guid artistId)
    {
        var baseItem = await _jellyfinApiClient.Items[artistId].GetAsync();
        if ((baseItem != null ? baseItem.Id == null : true) || baseItem.Name == null) return null;

        var result = new Artist
        {
            Id = baseItem.Id.Value,
            Name = baseItem.Name,
            HasArtwork = baseItem.ImageTags != null ? baseItem.ImageTags.AdditionalData.ContainsKey(ImageType.Primary.ToString()) : false
        };

        return result;
    }

    /// <summary>
    /// Get download stream for track
    /// </summary>
    /// <param name="trackId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentNullException"></exception>
    public async Task<byte[]> DownloadTrackAsync(Guid trackId, CancellationToken cancellationToken = default)
    {
        var stream = await _jellyfinApiClient.Items[trackId].Download.GetAsync(cancellationToken: cancellationToken).ConfigureAwait(false);
        if (stream == null)
            throw new ArgumentNullException();
        
        using var ms = new MemoryStream();
        await stream.CopyToAsync(ms, cancellationToken);
        return ms.ToArray();
    }

    /// <summary>
    /// Get artist by using track
    /// </summary>
    /// <param name="trackId"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    /// <exception cref="ArgumentException"></exception>
    public async Task<Guid?> GetArtistByTrackIdAsync(Guid trackId, CancellationToken cancellationToken = default)
    {
        var baseItem = await _jellyfinApiClient.Items[trackId].GetAsync(cancellationToken: cancellationToken).ConfigureAwait(false);

        if (baseItem == null)
            throw new ArgumentException($"No album found with id {trackId}");

        return baseItem.AlbumArtists != null ? baseItem.AlbumArtists.FirstOrDefault() != null ? baseItem.AlbumArtists.FirstOrDefault()?.Id != null ? baseItem.AlbumArtists.FirstOrDefault()?.Id : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null : baseItem.ArtistItems != null ? baseItem.ArtistItems.FirstOrDefault() != null ? baseItem.ArtistItems.FirstOrDefault()?.Id : null : null;
    }

    /// <summary>
    /// Get active access token
    /// </summary>
    /// <returns></returns>
    
    public string GetAccessToken()
    {
        return _sdkClientSettings.AccessToken ?? throw new ArgumentNullException();
    }

    /// <summary>
    /// Register media controls
    /// </summary>
    /// <returns></returns>
    public async Task RegisterMediaControlAsync()
    {
        await _jellyfinApiClient.Sessions.Capabilities.PostAsync(requestConfiguration =>
        {
            requestConfiguration.QueryParameters.PlayableMediaTypes = [MediaType.Audio];
            requestConfiguration.QueryParameters.SupportsMediaControl = true;
            requestConfiguration.QueryParameters.SupportedCommands = _commandTypes;
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// Unregister media controls
    /// </summary>
    /// <returns></returns>
    public async Task UnRegisterMediaControlAsync()
    {
        await _jellyfinApiClient.Sessions.Capabilities.PostAsync(requestConfiguration =>
        {
            requestConfiguration.QueryParameters.PlayableMediaTypes = [MediaType.Audio];
            requestConfiguration.QueryParameters.SupportsMediaControl = false;
        }).ConfigureAwait(false);
    }

    /// <summary>
    /// Check if track is part of active collection
    /// </summary>
    /// <param name="trackId"></param>
    /// <returns></returns>
    public async Task<bool> IsInActiveCollectionAsync(Guid trackId)
    {
        var queryResult = await _jellyfinApiClient.Items[trackId].Ancestors.GetAsync().ConfigureAwait(false);

        if (queryResult == null)
            return false;
        
        foreach (var item in queryResult)
        {
            if (item.CollectionType == BaseItemDto_CollectionType.Music && item.Id == _collectionId)
                return true;
        }
        
        return false;
    }

    /// <summary>
    /// Get tracks with ids
    /// </summary>
    /// <param name="playbackItemIds"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    
    public async Task<List<Track>> GetTracksAsync(List<Guid> trackIds, CancellationToken cancellationToken = default)
    {
        var trackResult = new List<Track>();

        var queryResult = await _jellyfinApiClient.Items.GetAsync(configuration =>
        {
            configuration.QueryParameters.Ids = [.. trackIds.Select(t => (Guid?)t)];
            configuration.QueryParameters.Fields = [ItemFields.SortName];
        }, cancellationToken).ConfigureAwait(false);

        if (queryResult != null ? queryResult.Items == null : true)
            return trackResult;

        for (var index = 0; index < queryResult.Items.Count; index++)
        {
            var baseItem = queryResult.Items[index];
            if (baseItem.Id == null || baseItem.Name == null && !baseItem.IndexNumber.HasValue ||
                !baseItem.AlbumId.HasValue)
                continue;

            trackResult.Add(new Track
            {
                Id = baseItem.Id.GetValueOrDefault(),
                Number = baseItem.IndexNumber ?? 0,
                Index = index,
                Name = baseItem.Name,
                Artist = baseItem.AlbumArtist ?? string.Empty,
                Album = baseItem.Album ?? string.Empty,
                RunTime = baseItem.RunTimeTicks.HasValue
                    ? TimeSpan.FromTicks(baseItem.RunTimeTicks.Value)
                    : TimeSpan.Zero,
                AlbumId = baseItem.AlbumId.Value,
                HasArtwork = !string.IsNullOrWhiteSpace(baseItem.AlbumPrimaryImageTag),
                HasLyrics = baseItem.HasLyrics != null && baseItem.HasLyrics.Value,
                Container =  baseItem.Container ?? "mp3",
                IsFavorite = baseItem.UserData?.IsFavorite ?? false,
            });
        }

        return trackResult;
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="playback"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task UpdatePlaybackProgressAsync(PlaybackInfo playback, CancellationToken cancellationToken)
    {
        var body = new PlaybackProgressInfo()
        {
            ItemId = playback.TrackId,
            NowPlayingQueue = [.. playback.TrackIds.Select(id => new QueueItem() { Id = id })],
            IsMuted = playback.IsMuted,
            IsPaused = playback.IsPaused,
            CanSeek = _canSeek,
            PlaySessionId = playback.PlaySessionId,
            SessionId = _sessionId,
            PositionTicks = playback.Position,
            VolumeLevel = playback.Volume
        };

        await _jellyfinApiClient.Sessions.Playing.Progress.PostAsync(body, cancellationToken: cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Logout session
    /// </summary>
    /// <returns></returns>
    public async Task LogoutAsync()
    {
        await _jellyfinApiClient.Sessions.Logout.PostAsync();
    }

    /// <summary>
    /// Check rescan status
    /// </summary>
    /// <param name="rescanCtsToken"></param>
    /// <returns></returns>
    public async Task<RescanInfo> CheckLibraryRescanStatus(CancellationToken rescanCtsToken)
    {
        var result = new RescanInfo();
        var tasks = await _jellyfinApiClient.ScheduledTasks.GetAsync(cancellationToken: rescanCtsToken);

        if (tasks == null)
            return result;
        
        var scanTask = tasks.FirstOrDefault(t => t.Key == "RefreshLibrary");
        if (scanTask == null) return result;
        
        result.IsRunning = scanTask.State == TaskInfo_State.Running;
        result.Progress = scanTask.CurrentProgressPercentage;
        result.LastResult = scanTask.LastExecutionResult?.ErrorMessage;
        return result;
    }

    /// <summary>
    /// Set track as favorite/unfavorite
    /// </summary>
    /// <param name="trackId"></param>
    /// <param name="favorite"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<bool> SetTrackAsFavoriteAsync(Guid trackId, bool favorite, CancellationToken cancellationToken)
    {
        if (!_userId.HasValue)
            return false;

        // Set as favorite
        if (favorite)
        {
            var updated = await _jellyfinApiClient.UserFavoriteItems[trackId].PostAsync(configuration =>
            {
                configuration.QueryParameters.UserId = _userId.Value;
            }, cancellationToken);
        
            return updated?.IsFavorite ?? false;
        }
        else
        {
            await _jellyfinApiClient.UserFavoriteItems[trackId].DeleteAsync(configuration =>
            {
                configuration.QueryParameters.UserId = _userId.Value;
            }, cancellationToken);
            return false;
        }
    }

    /// <summary>
    /// Get favorite track count
    /// </summary>
    /// <returns></returns>
    public async Task<int> GetFavoriteCount()
    {
        if (!_userId.HasValue)
            return 0;
            
        var favoriteCount = await _jellyfinApiClient.Items.Counts.GetAsync(configuration =>
        {
            configuration.QueryParameters.IsFavorite = true;
            configuration.QueryParameters.UserId = _userId.Value;
        }).ConfigureAwait(true);

        if (favoriteCount != null)
            return favoriteCount.SongCount ?? 0;
        return 0;
    }

    /// <summary>
    /// Get all favorite tracks
    /// </summary>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<List<Track>> GetFavoriteTracksAsync(CancellationToken cancellationToken)
    {
        var trackResult = new List<Track>();
        
        if (!_userId.HasValue)
            return trackResult;

        var queryResult = await _jellyfinApiClient.Items.GetAsync(configuration =>
        {
            configuration.QueryParameters.Fields = [ItemFields.SortName];
            configuration.QueryParameters.IsFavorite = true;
            configuration.QueryParameters.UserId = _userId.Value;
        }, cancellationToken).ConfigureAwait(false);

        if (queryResult?.Items == null)
            return trackResult;
        
        foreach (var baseItem in queryResult.Items)
        {
            if (baseItem.Id == null || baseItem.Name == null || !baseItem.IndexNumber.HasValue || !baseItem.AlbumId.HasValue)
                continue;

            trackResult.Add(new Track
            {
                Id = baseItem.Id.GetValueOrDefault(),
                Number = baseItem.IndexNumber ?? 0,
                Index = baseItem.IndexNumber.Value, // null is checked
                Name = baseItem.Name,
                Artist = baseItem.AlbumArtist ?? string.Empty,
                Album = baseItem.Album ?? string.Empty,
                RunTime = baseItem.RunTimeTicks.HasValue ? TimeSpan.FromTicks(baseItem.RunTimeTicks.Value) : TimeSpan.Zero,
                AlbumId = baseItem.AlbumId.Value,
                HasArtwork = !string.IsNullOrWhiteSpace(baseItem.AlbumPrimaryImageTag),
                HasLyrics = baseItem.HasLyrics ?? false,
                Container =  baseItem.Container ?? "mp3",
                IsFavorite = baseItem.UserData?.IsFavorite ?? false,
            });
        }
        
        return trackResult.OrderBy(t => t.Number).ToList();
    }

    /// <summary>
    /// Send server information about stopping playback
    /// </summary>
    /// <param name="sessionId"></param>
    /// <param name="trackId"></param>
    /// <param name="queue"></param>
    public async Task StopPlaybackAsync(string sessionId, Guid trackId, List<Track> queue)
    {
        var body = new PlaybackStopInfo
        {
            ItemId = trackId,
            SessionId = _sessionId,
            PlaySessionId = sessionId,
            Failed = false,
            NowPlayingQueue = [.. queue.Select(q => new QueueItem() {  Id = q.Id })],
        };

        await _jellyfinApiClient.Sessions.Playing.Stopped.PostAsync(body).ConfigureAwait(true);
    }
}