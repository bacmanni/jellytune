using Adw;
using Gdk;
using Gio;
using GLib;
using GObject;
using Gtk;
using JellyTune.Gnome.DBus;
using JellyTune.Gnome.Helpers;
using JellyTune.Shared.Controls;
using JellyTune.Shared.Enums;
using JellyTune.Shared.Events;
using JellyTune.Shared.Models;
using AboutDialog = Adw.AboutDialog;
using Application = Adw.Application;
using ApplicationWindow = Adw.ApplicationWindow;
using Dialog = Adw.Dialog;
using HeaderBar = Adw.HeaderBar;
using Object = GObject.Object;
using ShortcutsSection = Adw.ShortcutsSection;
using Spinner = Adw.Spinner;
using Task = System.Threading.Tasks.Task;
using Window = Gtk.Window;

namespace JellyTune.Gnome.Views;

/// <summary>
/// The MainWindow for the application
/// </summary>
[Subclass<ApplicationWindow>(qualifiedName: "JellyTuneMainWindow")]
[Template<AssemblyResource>("JellyTune.Gnome.Blueprints.window.ui")]
public partial class MainWindow
{
    private MainWindowController _controller;
    private Application _application;
    
    private StartupController _startupController;

    private DBusService _dBusService;
    
    private PlayerController _playerController;
    private PlayerView  _playerView;

    private PlayerExtendedController _playerExtendedController;
    private PlayerExtendedView _playerExtendedView;

    private ArtistAlbumController _artistAlbumController;

    private AlbumController _albumController;
    private AlbumView _albumView;
    
    private AlbumlistController _albumlistController;
    private AlbumListView _albumListView;
    
    private SearchController _searchController;
    private SearchView _searchView;
    
    private QueueListController _queueListController;
    private QueueListView _queueListView;
    
    private PlaylistController _playlistController;
    private PlaylistView _playlistView;

    private PlaylistTracksController _playlistTracksController;
    private PlaylistTracksView _playlistTracksView;

    private FavoriteTracksController _favoriteTracksController;
    private FavoriteTracksView _favoriteTracksView;
    
    private PreferencesController _preferencesController;
    private PreferencesView _preferencesView;
    
    private int _breakpoint = 500;
    
    private SimpleAction _refreshAction;
    private SimpleAction _viewAction;
    private SimpleAction _searchTypeAction;
    
    private Adw.TimedAnimation? _backgroundAnimation;
    private CancellationTokenSource? _menuUpdateCancellationCts;
    private CancellationTokenSource? _searchAlbumsCts;

    [Connect] private ToastOverlay _remoteControlOverlay;
    
    [Connect] private DownloadButton _downloadAlbumButton;
    [Connect] private DownloadButton _downloadPlaylistButton;
    
    [Connect] private Stack _applicationBackgroundStack;
    [Connect] private Box _applicationBackgroundTint;
    [Connect] private Picture _applicationBackground1;
    [Connect] private Picture _applicationBackground2;
    
    [Connect] private Button _searchButton;
    [Connect] private SearchEntry _searchField;
    [Connect] private MenuButton _searchType;
    [Connect] private Box _playerPosition;
    
    [Connect] private Box _player;
    [Connect] private Revealer _playerRevealer;
    
    [Connect] private MenuButton _menuButton;
    [Connect] private Spinner _spinner;
    
    [Connect] private ViewSwitcher _switcherTitle;
    [Connect] private NavigationPage _mainView;
    [Connect] private NavigationPage _albumDetails;
    [Connect] private NavigationPage _searchAlbums;
    [Connect] private NavigationPage _queueList;
    [Connect] private NavigationPage _playlistTracks;
    [Connect] private NavigationPage _favoriteTracks;
    
    [Connect] private NavigationView _rootView;
    [Connect] private ToolbarView _mainToolbarView;
    [Connect] private ToolbarView _albumDetailsToolbarView;
    [Connect] private ToolbarView _searchToolbarView;
    [Connect] private ToolbarView _queueListToolbarView;
    [Connect] private ToolbarView _playlistTracksToolbarView;
    [Connect] private ToolbarView _favoriteTracksToolbarView;
    
    [Connect] private HeaderBar _mainHeaderBar;
    [Connect] private ViewStack _mainViewStack;

    [Connect] private Box _mainStackAlbums;
    [Connect] private Box _mainStackPlaylists;
    
    // This is stupid hack. Used for displaying shadow correctly on player
    [Connect] private Box _mainFooter;
    [Connect] private Box _albumDetailsFooter;
    [Connect] private Box _searchFooter;
    [Connect] private Box _queueListFooter;
    [Connect] private Box _playlistTracksFooter;
    [Connect] private Box _favoriteTracksFooter;
    
    // Navigation view buttons
    [Connect] private Button _artistAlbumsButton;
    [Connect] private Button _queueListShuffleButton;
    [Connect] private Button _queueListAlbumButton;
    [Connect] private Button _queueListArtistAlbumsButton;
    [Connect] private Button _favoritesShuffleButton;
    
    private bool _initialized;
    private bool _closeRequestInProgress;
    private bool _applicationHeld;

    public bool IsApplicationHeld => _applicationHeld;
    
    public static MainWindow NewWithValues(MainWindowController controller, Application application)
    {
        Console.WriteLine("Creating new MainWindow");
        var obj =  NewWithProperties([]);
        obj._controller = controller;
        obj._application = application;
        obj.InitializeController();
        return obj;
    }

    private void InitializeController()
    {
        _controller.OnApplicationBackgroundChanged += ControllerOnApplicationBackgroundChanged;
        _controller.PlayerService.OnPlayerStateChanged += OnPlayerStateChanged;
        _controller.ConfigurationService.OnSaved += ConfigurationServiceOnSaved;
        _controller.JellyTuneWebSocketService.OnActionReceived += JellyTuneWebSocketServiceOnActionReceived;
        
        // Album list
        _albumlistController = new AlbumlistController(_controller.JellyTuneApiService,
            _controller.ConfigurationService, _controller.FileService);
        _albumlistController.OnAlbumClicked += AlbumListControllerOnAlbumClicked;
        _albumListView = AlbumListView.NewWithValues(_albumlistController);
        
        //Album details
        _albumController = new AlbumController(_controller.JellyTuneApiService, _controller.ConfigurationService, _controller.PlayerService, _controller.FileService, _controller.FavoriteService);
        _albumView = AlbumView.NewWithValues(_albumController);
        _albumController.OnAlbumChanged += AlbumControllerOnAlbumChanged;
        
        // Startup
        _startupController = new StartupController(_controller.JellyTuneApiService, _controller.ConfigurationService);

        // Media controls
        _dBusService = new DBusService(this, _controller.FileService, _controller.PlayerService, _controller.ApplicationInfo);
        
        //Audio player
        _playerExtendedController = new PlayerExtendedController(_controller.PlayerService, _controller.ConfigurationService);
        
        _playerController = new PlayerController(_controller.JellyTuneApiService, _controller.ConfigurationService, _controller.PlayerService);
        _playerController.OnShowPlaylistClicked += PlayerControllerOnShowPlaylistClicked;
        _playerController.OnShowShowLyricsClicked += PlayerControllerOnShowShowLyricsClicked;
        _playerView = PlayerView.NewWithValues(_playerController, _playerExtendedController);
        
        _playerExtendedView = PlayerExtendedView.NewWithValues(_playerExtendedController);

        _artistAlbumController = new ArtistAlbumController(_controller.JellyTuneApiService, _controller.FileService);
        
        // Search
        _searchController = new SearchController(_controller.JellyTuneApiService, _controller.FileService);
        _searchController.OnAlbumClicked += SearchControllerOnAlbumClicked;
        _searchView = SearchView.NewWithValues(_searchController);
        
        // Queue list for currently playling queue
        _queueListController = new QueueListController(_controller.PlayerService, _controller.FileService, _controller.FavoriteService, _controller.ConfigurationService);
        _queueListView = QueueListView.NewWithValues(_queueListController);
        
        // Playlist
        _playlistController = new PlaylistController(_controller.JellyTuneApiService, _controller.ConfigurationService, _controller.FileService);
        _playlistView = PlaylistView.NewWithValues(_playlistController);
        _playlistController.OnPlaylistClicked += PlaylistControllerOnPlaylistClicked;
        _playlistController.OnPlaylistActionClicked += PlaylistControllerOnPlaylistActionClicked;
        
        _playlistTracksController = new PlaylistTracksController(_controller.JellyTuneApiService, _controller.PlayerService, _controller.FileService, _controller.FavoriteService, _controller.ConfigurationService);
        _playlistTracksView = PlaylistTracksView.NewWithValues(_playlistTracksController);
        _playlistTracksController.OnPlaylistTracksStateChanged += PlaylistTracksControllerOnPlaylistTracksStateChanged;

        _favoriteTracksController = new FavoriteTracksController(_controller.JellyTuneApiService, _controller.PlayerService, _controller.FileService, _controller.FavoriteService, _controller.ConfigurationService);
        _favoriteTracksView = FavoriteTracksView.NewWithValues(_favoriteTracksController);
        _favoriteTracksController.OnFavoriteTracksStateChanged += FavoriteTracksControllerOnFavoriteTracksStateChanged;
        
        _preferencesController = new PreferencesController(_controller.ConfigurationService, _controller.JellyTuneApiService, _controller.DownloadService);
        _preferencesView = PreferencesView.NewWithValues(_preferencesController, _controller.ConfigurationService, _controller.JellyTuneApiService, _controller.DownloadService);
        
        //Refresh application
        _refreshAction = SimpleAction.New("refresh", null);
        _refreshAction.OnActivate += ActRefreshOnActivate;
        AddAction(_refreshAction);
        _application.SetAccelsForAction("win.refresh", new[] { "<Primary>r" });

        //Preferences Action
        var actPreferences = SimpleAction.New("preferences", null);
        actPreferences.OnActivate += ActPreferencesOnActivate;
        AddAction(actPreferences);
        _application.SetAccelsForAction("win.preferences", new[] { "<Primary>comma" });
        
        //About Action
        var actAbout = SimpleAction.New("about", null);
        actAbout.OnActivate += ActAboutOnActivate;
        AddAction(actAbout);

        var actShortcuts = SimpleAction.New("shortcuts", null);
        actShortcuts.OnActivate += ActShortcutOnActivate;
        AddAction(actShortcuts);
        _application.SetAccelsForAction("win.shortcuts", new[] { "<Primary>question" });
        
        //Search
        var actSearchBar = SimpleAction.New("search", null);
        actSearchBar.OnActivate += ActShowSearchBarOnActivate;
        AddAction(actSearchBar);
        _application.SetAccelsForAction("win.search", new[] { "<Primary>f" });

        // Search type
        _searchTypeAction = SimpleAction.NewStateful(
            "search_type",
            VariantType.String,
            Variant.NewString("All")
        );
        
        _searchTypeAction.OnChangeState += (_, args) =>
        {
            if (args.Value == null)
                return;
                
            _searchTypeAction.SetState(args.Value);
            
            if (!string.IsNullOrEmpty(_searchField.GetText()))
            {
                SearchFieldOnSearchChanged(_searchField, EventArgs.Empty);
            }
        };
        AddAction(_searchTypeAction);
        
        // Basic controls
        var actNextTrack = SimpleAction.New("track_next", null);
        actNextTrack.OnActivate += ActNextTrackOnActivate;
        AddAction(actNextTrack);
        _application.SetAccelsForAction("win.track_next", new[] { "<Primary>Right" });

        var actPrevious = SimpleAction.New("track_previous", null);
        actPrevious.OnActivate += ActPreviousOnActivate;
        AddAction(actPrevious);
        _application.SetAccelsForAction("win.track_previous", new[] { "<Primary>Left" });
        
        var actPlayPause = SimpleAction.New("track_play", null);
        actPlayPause.OnActivate += ActPlayPauseOnActivate;
        AddAction(actPlayPause);
        _application.SetAccelsForAction("win.track_play", new[] { "<Primary>space" });

        var actVolumeUp = SimpleAction.New("volume_up", null);
        actVolumeUp.OnActivate += ActVolumeUpOnActivate;
        AddAction(actVolumeUp);
        _application.SetAccelsForAction("win.volume_up", new[] { "<Primary>Up" });
        
        var actVolumeDown = SimpleAction.New("volume_down", null);
        actVolumeDown.OnActivate += ActVolumeDownOnActivate;
        AddAction(actVolumeDown);
        _application.SetAccelsForAction("win.volume_down", new[] { "<Primary>Down" });
        
        // Lyrics
        var actLyrics = SimpleAction.New("track_lyrics", null);
        actLyrics.OnActivate += ActLyricsOnActivate;
        AddAction(actLyrics);
        _application.SetAccelsForAction("win.track_lyrics", new[] { "<Primary>l" });

        var actPlaylist = SimpleAction.New("playlist", null);
        actPlaylist.OnActivate += ActPlaylistOnActivate;
        AddAction(actPlaylist);
        _application.SetAccelsForAction("win.playlist", new[] { "<Primary>p" });
        
        // Open album
        var actOpenAlbum = SimpleAction.New("open_album", VariantType.String);
        actOpenAlbum.OnActivate += ActOpenAlbumOnActivate;
        AddAction(actOpenAlbum);

        //Quit Action
        var actQuit = SimpleAction.New("quit", null);
        //actQuit.OnActivate += Quit;
        AddAction(actQuit);
        _application.SetAccelsForAction("win.quit", new[] { "<Primary>q" });

        // Event for selected view
        _viewAction = SimpleAction.NewStateful(
            "view",
            VariantType.String,
            Variant.NewString("page1")
        );
        
        _viewAction.OnChangeState += (_, args) =>
        {
            if (args.Value == null)
                return;
                
            _viewAction.SetState(args.Value);
            var newState = args.Value.Print(false).Trim('\'');
            
            if (_mainViewStack.VisibleChildName != newState)
                _mainViewStack.SetVisibleChildName(newState);
        };
        AddAction(_viewAction);
        _application.SetAccelsForAction("win.view('page1')", new[] { "<Primary>1" });
        _application.SetAccelsForAction("win.view('page2')", new[] { "<Primary>2" });
        
        SetIconName(_controller.ApplicationInfo.Icon);
        SetWindowSize(350, 600);
        
        _mainViewStack.OnNotify += (_, args) =>
        {
            if (args.Pspec.GetName() == "visible-child")
            {
                if (_mainViewStack.VisibleChildName != null) 
                    _viewAction.ChangeState(Variant.NewString(_mainViewStack.VisibleChildName));
            }
        };
        
        _downloadAlbumButton.Initialize(_controller.DownloadService);
        _downloadAlbumButton.OnDownloadClicked += DownloadAlbumButtonOnDownloadClicked;
        _downloadAlbumButton.OnDeleteClicked += DownloadAlbumButtonOnDeleteClicked;

        _downloadPlaylistButton.Initialize(_controller.DownloadService);
        _downloadPlaylistButton.OnDownloadClicked += DownloadPlaylistButtonOnDownloadClicked;
        _downloadPlaylistButton.OnDeleteClicked += DownloadPlaylistButtonOnDeleteClicked;

        _artistAlbumsButton.OnClicked += ShowArtistAlbumsButtonOnClicked;
        _queueListShuffleButton.OnClicked += QueueListShuffleButtonOnClicked;
        _queueListAlbumButton.OnClicked += QueueListAlbumButtonOnClicked;
        _queueListArtistAlbumsButton.OnClicked += QueueListArtistAlbumsButtonOnClicked;
        _favoritesShuffleButton.OnClicked += FavoritesShuffleButtonOnClicked;
        _spinner.SetVisible(false);
        _rootView.SetVisible(true);
        
        _mainStackAlbums.Append(_albumListView);
        _albumDetailsToolbarView.SetContent(_albumView);
        _player.Append(_playerView);
        _playerPosition.Append(_playerExtendedView);
        _searchToolbarView.SetContent(_searchView);
        _searchField.OnSearchChanged += SearchFieldOnSearchChanged;
        _queueListToolbarView.SetContent(_queueListView);
        _mainStackPlaylists.Append(_playlistView);
        _playlistTracksToolbarView.SetContent(_playlistTracksView);
        _favoriteTracksToolbarView.SetContent(_favoriteTracksView);
        OnNotify += OnWindowNotify;
        OnCloseRequest += OnWindowCloseRequest;
        _ = UpdateMainMenu();
        _initialized = true;
    }

    private void FavoritesShuffleButtonOnClicked(Button sender, EventArgs args)
    {
        _favoriteTracksController.Shuffle();
    }

    private void FavoriteTracksControllerOnFavoriteTracksStateChanged(object? sender, EventArgs e)
    {
        _favoritesShuffleButton.SetSensitive(true);
    }

    private void PlaylistControllerOnPlaylistActionClicked(object? sender, ActionItemType e)
    {
        _favoritesShuffleButton.SetSensitive(false);
        ResetNavigationView();
        _ = _favoriteTracksController.Refresh();
        _rootView.Push(_favoriteTracks);
    }

    private void JellyTuneWebSocketServiceOnActionReceived(object? sender, WebSocketEventArgs e)
    {
        var toast = Toast.New($"Remote: {e.Message}");
        toast.SetTimeout(3);
        _remoteControlOverlay.AddToast(toast);
    }

    private bool OnWindowCloseRequest(Window sender, EventArgs args)
    {
        if (_closeRequestInProgress) return false;
        
        _closeRequestInProgress = true;
        if (_controller.ConfigurationService.Get().CloseWindowToBackground)
        {
            _ = CloseToBackgroundAsync();
            return true;
        }

        _closeRequestInProgress = false;
        _application.ActivateAction("quit", null);
        return true;
    }
    
    private async Task CloseToBackgroundAsync()
    {
        if (_dBusService.BackgroundService == null) throw new ArgumentNullException();

        var allowed = await _dBusService.BackgroundService.RequestBackgroundAsync("Closing window");
        if (!allowed)
            _application.ActivateAction("quit", null);

        if (!_applicationHeld)
        {
            _application.Hold();
            _applicationHeld = true;
        }
        
        Hide();
        _closeRequestInProgress = false;
    }

    
    private void ActPlaylistOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        if (_controller.PlayerService.HasTracks())
        {
            ResetNavigationView();
            _queueListController.Update();
            _rootView.Push(_queueList);
        }
    }

    private void PlaylistTracksControllerOnPlaylistTracksStateChanged(object? sender, ListUpdateArgs e)
    {
        _downloadPlaylistButton.UpdateSensitivity(true);
    }

    private void DownloadPlaylistButtonOnDeleteClicked(object? sender, DownloadArgs e)
    {
        var parent = _playlistTracksController.Playlist?.Id ?? throw new ArgumentNullException();
        _controller.DownloadService.DeleteParent(parent);
    }

    private void DownloadAlbumButtonOnDeleteClicked(object? sender, DownloadArgs e)
    {
        var parent = _albumController.Album?.Id ?? throw new ArgumentNullException();
        _controller.DownloadService.DeleteParent(parent);
    }

    private void DownloadPlaylistButtonOnDownloadClicked(object? sender, DownloadArgs e)
    {
        var parent = _playlistTracksController.Playlist?.Id ?? throw new ArgumentNullException();
        var tracks = _playlistTracksController.Tracks.ToList();
        _ = _controller.DownloadService.DownloadTracksAsync(parent, tracks);
    }

    private void DownloadAlbumButtonOnDownloadClicked(object? sender, DownloadArgs e)
    {
        var parent = _albumController.Album?.Id ?? throw new ArgumentNullException();
        var tracks = _albumController.Tracks.ToList();
        _ = _controller.DownloadService.DownloadTracksAsync(parent, tracks);
    }

    private void ConfigurationServiceOnSaved(object? sender, ConfigurationArgs e)
    {
        if (e.Changes.ContainsKey("ServerUrl") || e.Changes.ContainsKey("Username") || e.Changes.ContainsKey("Password") || e.Changes.ContainsKey("CollectionId") ||  e.Changes.ContainsKey("PlaylistCollectionId"))
        {
            _ = RefreshLists();
        }

        if (e.Changes.ContainsKey("AllowRemoteControl"))
        {
            if (e.Configuration.AllowRemoteControl)
                _controller.JellyTuneWebSocketService.StartAsync();
            else
                _controller.JellyTuneWebSocketService.DisconnectAsync();
        }
    }

    private void ControllerOnApplicationBackgroundChanged(object? sender, EventArgs e)
    {
        if (_controller.Background != null)
        {
            try
            {
                var texture = GtkHelper.CreateBlurredTextureFromBytes(_controller.Background);
                FadeBackgroundTo(texture);
            }
            catch (Exception exception)
            {
                Console.WriteLine($"{exception.Message}");
                Console.WriteLine(exception.StackTrace);
                FadeBackgroundTo(null);
            }
        }
        else
        {
            FadeBackgroundTo(null);
        }
    }

    private void FadeBackgroundTo(Paintable? paintable)
    {
        if (paintable == null)
        {
            // Handle header tint
            if (HasCssClass("background-blur"))
                RemoveCssClass("background-blur");
                
            // Tint off?
            if (_applicationBackgroundTint.GetOpacity() > 0)
            {
                var target = Adw.PropertyAnimationTarget.New(_applicationBackgroundTint, "opacity");
                _backgroundAnimation = TimedAnimation.New(_applicationBackgroundTint, 1, 0, 500, target);
                _backgroundAnimation.Easing = Easing.EaseOutCubic;
                _backgroundAnimation.Play();
            }

            // Handle when no album art
            if (_applicationBackgroundStack.GetVisibleChild() == _applicationBackground1)
            {
                _applicationBackground2.SetPaintable(null);
                _applicationBackgroundStack.SetVisibleChild(_applicationBackground2);
            }
            else
            {
                _applicationBackground1.SetPaintable(null);
                _applicationBackgroundStack.SetVisibleChild(_applicationBackground1);
            }
        }
        else
        {
            // Handle header tint
            if (!HasCssClass("background-blur"))
                AddCssClass("background-blur");
            
            // Handle tint
            if (_applicationBackgroundTint.GetOpacity() == 0)
            {
                var target = Adw.PropertyAnimationTarget.New(_applicationBackgroundTint, "opacity");
                _backgroundAnimation = TimedAnimation.New(_applicationBackgroundTint, 0, 1, 500, target);
                _backgroundAnimation.Easing = Easing.EaseOutCubic;
                _backgroundAnimation.Play();
            }
            
            // Handle background switch
            if (_applicationBackgroundStack.GetVisibleChild() == _applicationBackground1)
            {
                _applicationBackground2.SetPaintable(paintable);
                _applicationBackgroundStack.SetVisibleChild(_applicationBackground2);
            }
            else
            {
                _applicationBackground1.SetPaintable(paintable);
                _applicationBackgroundStack.SetVisibleChild(_applicationBackground1);
            }
        }
    }
    
    private void QueueListArtistAlbumsButtonOnClicked(Button sender, EventArgs args)
    {
        var trackId = _controller.PlayerService.GetSelectedTrack() != null ? _controller.PlayerService.GetSelectedTrack()?.Id : null;
        if (!trackId.HasValue) return;
        
        var artistAlbumView = ArtistAlbumView.NewWithValues(_artistAlbumController);
        _ = _artistAlbumController.OpenByTrackIdAsync(trackId.Value);
        artistAlbumView.Present(this);
        artistAlbumView.OnClosed += ArtistAlbumViewOnClosed;
    }

    private void QueueListAlbumButtonOnClicked(Button sender, EventArgs args)
    {
        var albumId = _playerController.PlayerService.GetSelectedAlbum() != null ? _playerController.PlayerService.GetSelectedAlbum()?.Id : null;
        if (albumId == null) return;

        _ = _albumController.OpenAsync(albumId.Value);
        _rootView.Push(_albumDetails);
    }

    private void AlbumControllerOnAlbumChanged(object? sender, AlbumStateArgs e)
    {
        if (e is { UpdateAlbum: false, UpdateTracks: false, UpdateTrackState: false, UpdateArtwork: false })
        {
            _artistAlbumsButton.SetSensitive(false);
        }
        else if (e.UpdateAlbum)
        {
            _artistAlbumsButton.SetSensitive(true);
            _downloadAlbumButton.UpdateSensitivity(true);
        }
    }

    private void QueueListShuffleButtonOnClicked(Button sender, EventArgs args)
    {
        _queueListController.ShuffleTracks();
    }

    private void ShowArtistAlbumsButtonOnClicked(Button sender, EventArgs args)
    {
        var artistId = _albumController.Album?.ArtistId;
        if (artistId == null) return;
        
        var artistAlbumView = ArtistAlbumView.NewWithValues(_artistAlbumController);
        _ = _artistAlbumController.OpenByArtistIdAsync(artistId.Value);
        artistAlbumView.Present(this);
        artistAlbumView.OnClosed += ArtistAlbumViewOnClosed;
    }

    private void ActShortcutOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        var shortcuts = ShortcutsDialog.New();
        
        var general = ShortcutsSection.New("General");
        general.Add(CreateShortcutsItem("Show Albums", "win.view('page1')"));
        general.Add(CreateShortcutsItem("Show Playlists", "win.view('page2')"));
        general.Add(CreateShortcutsItem("Show Search", "win.search"));
        general.Add(CreateShortcutsItem("Refresh Albums From Server", "win.refresh"));
        general.Add(CreateShortcutsItem("Show Preferences", "win.preferences"));
        general.Add(CreateShortcutsItem("Quit", "win.quit"));
        shortcuts.Add(general);
        
        var player = ShortcutsSection.New("Player");
        player.Add(CreateShortcutsItem("Play/Pause", "win.track_play"));
        player.Add(CreateShortcutsItem("Next Track", "win.track_next"));
        player.Add(CreateShortcutsItem("Previous Track", "win.track_previous"));
        player.Add(CreateShortcutsItem("Volume Up", "win.volume_up"));
        player.Add(CreateShortcutsItem("Volume Down", "win.volume_down"));
        player.Add(CreateShortcutsItem("Show Active Playlist", "win.playlist"));
        player.Add(CreateShortcutsItem("Show Playing Track Lyrics", "win.track_lyrics"));
        shortcuts.Add(player);
        
        shortcuts.Present(this);
        shortcuts.OnClosed += ShortcutsWindowOnClosed;
    }

    private ShortcutsItem CreateShortcutsItem(string title, string acceleratorName, string? subtitle = null)
    {
        var accelerators = _application.GetAccelsForAction(acceleratorName);
        if (accelerators.Length != 1)
            throw new Exception("Missing or too many accelerators");
            
        var item = ShortcutsItem.New(title, accelerators[0]);
        if (subtitle != null)
            item.Subtitle = subtitle;
        
        return item;
    }
    
    private void ShortcutsWindowOnClosed(Dialog sender, EventArgs args)
    {
        sender.OnClosed -= ShortcutsWindowOnClosed;
        sender.Dispose();
    }

    private void ActOpenAlbumOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        if (args.Parameter == null) return;
        
        var albumIdParameter = args.Parameter.GetString(out _);
        var albumId = Guid.Parse(albumIdParameter);
        
        var visibleTag = _rootView.VisiblePageTag;
        if ((_albumController.Album != null && albumId == _albumController.Album.Id) && visibleTag == "album_details") return;
        
        ResetNavigationView();
        _downloadAlbumButton.UpdateSensitivity(true);
        _downloadAlbumButton.SetParent(albumId);
        _ = _albumController.OpenAsync(albumId);
        _rootView.Push(_albumDetails);
    }

    private void ArtistAlbumViewOnClosed(Dialog sender, EventArgs args)
    {
        sender.OnClosed -= ArtistAlbumViewOnClosed;
        sender.Dispose();
    }

    private void ActVolumeDownOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        var previous = _controller.PlayerService.GetVolumePercent() - 15;
        
        if (previous <= 0)
            previous = 0;
        
        _controller.PlayerService.SetVolumePercent(previous);
    }

    private void ActVolumeUpOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        var next = _controller.PlayerService.GetVolumePercent() + 15;
        if (next > 100)
            next = 100;
        
        _controller.PlayerService.SetVolumePercent(next);
    }

    private void ActLyricsOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        _playerController.ShowShowLyrics();
    }

    private void ActPlayPauseOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        _controller.PlayerService.StartOrPauseTrackAsync();
    }

    private void ActPreviousOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        _controller.PlayerService.PreviousTrackAsync();
    }

    private void ActNextTrackOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        _controller.PlayerService.NextTrackAsync();
    }

    private void PlaylistControllerOnPlaylistClicked(object? sender, Guid id)
    {
        ResetNavigationView();
        _downloadAlbumButton.UpdateSensitivity(false);
        _downloadPlaylistButton.SetParent(id);
        _ = _playlistTracksController.OpenPlaylist(id);
        _rootView.Push(_playlistTracks);
    }

    private void OnWindowNotify(Object sender, NotifySignalArgs args)
    {
        var name = args.Pspec.GetName();
        if (name != "default-width" && name != "maximized") return;
        _ = UpdateMainMenu(name == "maximized");
    }

    private async Task RefreshLists(bool reload = false)
    {
        Console.WriteLine("Refreshing lists");
        _refreshAction.SetEnabled(false);
        await Task.WhenAll(_albumlistController.RefreshAsync(reload), _playlistController.RefreshAsync(reload));
        _refreshAction.SetEnabled(true);
    }
    
    private async Task UpdateMainMenu(bool delay = false)
    {
        if (!_initialized) return;
        if (!_controller.HasMultipleCollections()) return;
        
        _menuUpdateCancellationCts?.Cancel();
        _menuUpdateCancellationCts = new CancellationTokenSource();
        var width1 = GetScreenSize().Item1;

        if (delay)
        {
            int? width2;
            
            do
            {
                width1 = GetAllocatedWidth();
                await Task.Delay(50, _menuUpdateCancellationCts.Token);
                width2 = GetAllocatedWidth();
            } while (width1 != width2);
            
            if (_menuUpdateCancellationCts.IsCancellationRequested) return;
        }

        var show = width1 < _breakpoint;
        var mainMenu = _menuButton.MenuModel as Menu;
        if (mainMenu == null) throw new Exception("Main menu not found");
        
        var existingSection = mainMenu.GetItemLink(0, "section") as Menu;
        if (existingSection == null) throw new Exception("Section not found");
        
        var hasSection = existingSection.GetItemAttributeValue(0, "action", VariantType.String)?.Print(false)
            .Trim('\'').Contains("win.view");
        if (show)
        {
            _mainHeaderBar.TitleWidget?.SetVisible(false);
            
            if (hasSection is false or null)
            {
                var section = Menu.New();
                section.Insert(0, "Music", "win.view('page1')");
                section.Insert(1, "Playlist", "win.view('page2')");
                mainMenu.InsertSection(0, null, section);
            }
        }
        else
        {
            _mainHeaderBar.TitleWidget?.SetVisible(true);

            if (hasSection is true)
            {
                mainMenu.Remove(0);
            }
        }
    }

    private void OnPlayerStateChanged(object? sender, PlayerStateArgs args)
    {
        if (args.State is PlayerState.Playing or PlayerState.Stopped or PlayerState.Paused)
        {
            if (!_mainFooter.IsVisible())
                _mainFooter.SetVisible(true);
                
            if (!_albumDetailsFooter.IsVisible())
                _albumDetailsFooter.SetVisible(true);
                
            if (!_playerRevealer.GetChildRevealed())
                _playerRevealer.SetRevealChild(true);
                
            if (!_playerPosition.IsVisible())
                _playerPosition.SetVisible(true);
                
            if (!_searchFooter.IsVisible())
                _searchFooter.SetVisible(true);
                
            if (!_queueListFooter.IsVisible())
                _queueListFooter.SetVisible(true);

            if (!_playlistTracksFooter.IsVisible())
                _playlistTracksFooter.SetVisible(true);
            
            if (!_favoriteTracksFooter.IsVisible())
                _favoriteTracksFooter.SetVisible(true);
            
            UpdateHeader(true);
        }
        else if (args.State is PlayerState.None)
        {
            _playerRevealer.SetRevealChild(false);
            _mainFooter.SetVisible(false);
            _albumDetailsFooter.SetVisible(true);
            _searchFooter.SetVisible(true);
            _queueListFooter.SetVisible(false);
            _playlistTracksFooter.SetVisible(false);
            _playerPosition.SetVisible(false);
            _favoriteTracksFooter.SetVisible(false);
            
            // This state is only ran when song stops. Queue should close too
            if (_rootView.VisiblePage == _queueList)
                ResetNavigationView();
            
            UpdateHeader(false);
        }
    }

    private void UpdateHeader(bool visible)
    {
        _queueListAlbumButton.SetSensitive(visible);
        _queueListArtistAlbumsButton.SetSensitive(visible);
    }
    
    private void SearchFieldOnSearchChanged(SearchEntry sender, EventArgs args)
    {
        _searchAlbumsCts?.Cancel();
        _searchAlbumsCts?.Dispose();
        
        _searchAlbumsCts = new CancellationTokenSource();
        var cancellationToken = _searchAlbumsCts.Token;

        var value = sender.GetText();
        
        if (string.IsNullOrEmpty(value))
        {
            _searchController.StartSearch();
        }
        else
        {
            var selectedType = _searchTypeAction.GetState()?.GetString(out var length);
            var type = selectedType is "All" or null ? (SearchType?)null : Enum.Parse<SearchType>(selectedType);
            _ = _searchController.SearchAlbumsAsync(value, type, cancellationToken);
        }
    }
    
    public (int, int) GetScreenSize()
    {
        return (DefaultWidth, DefaultHeight);
    }

    private void SetWindowSize(int width, int height)
    {
        var savedSize = _controller.GetWindowSize();
        if (savedSize.HasValue)
        {
            SetDefaultSize(savedSize.Value.Item1, savedSize.Value.Item2);
            return;
        }

        // Couldn't get monitor size. Use default size
        SetDefaultSize(width, height);
    }

    private void ResetNavigationView()
    {
        var visibleTag = _rootView.VisiblePageTag;
        while (visibleTag != "main_view")
        {
            _rootView.Pop();
            visibleTag = _rootView.VisiblePageTag;
        }
    }
    
    private void PlayerControllerOnShowShowLyricsClicked(object? sender, AlbumArgs e)
    {
        var controller = new LyricsController(_controller.JellyTuneApiService, _controller.PlayerService, _controller.ConfigurationService);
        var lyrics = LyricsView.NewWithValues(controller);
        lyrics.Present(this);
        _ = controller.UpdateAsync();
        lyrics.OnClosed += LyricsOnClosed;
    }

    private void LyricsOnClosed(Dialog sender, EventArgs args)
    {
        sender.OnClosed -= LyricsOnClosed;
        sender.Dispose();
    }

    private void PlayerControllerOnShowPlaylistClicked(object? sender, AlbumArgs e)
    {
        ResetNavigationView();
        _queueListController.Update();
        _rootView.Push(_queueList);
    }

    private void SearchControllerOnAlbumClicked(object? sender, AlbumArgs args)
    {
        _downloadAlbumButton.UpdateSensitivity(false);
        _downloadAlbumButton.SetParent(args.AlbumId);
        _ = _albumController.OpenAsync(args.AlbumId, args.TrackId);
        _rootView.Push(_albumDetails);
    }

    private void AlbumListControllerOnAlbumClicked(object? sender, Guid albumId)
    {
        _downloadAlbumButton.UpdateSensitivity(false);
        _downloadAlbumButton.SetParent(albumId);
        _ = _albumController.OpenAsync(albumId);
        _rootView.Push(_albumDetails);
    }

    private void ActRefreshOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        _ = RefreshLists(true);
    }

    private void ActAboutOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        var about = AboutDialog.New();
        about.ApplicationName = _controller.ApplicationInfo.Name;
        about.ApplicationIcon = _controller.ApplicationInfo.Icon;
        about.DeveloperName = _controller.ApplicationInfo.Developer;
        about.Version = _controller.ApplicationInfo.Version;
        about.Website = _controller.ApplicationInfo.Website;
        about.IssueUrl = _controller.ApplicationInfo.IssueUrl;
        about.LicenseType = License.Gpl30;
        about.Designers = _controller.ApplicationInfo.Designers ?? [];
        about.Artists = _controller.ApplicationInfo.Artists ?? [];
        about.Developers = _controller.ApplicationInfo.Developers ?? [];
        about.Present(this);
        about.OnClosed += AboutOnClosed;
    }

    private void AboutOnClosed(Dialog sender, EventArgs args)
    {
        sender.OnClosed -= AboutOnClosed;
        sender.Dispose();
    }

    /// <summary>
    /// Show preferences dialog
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="args"></param>
    private void ActPreferencesOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        // Pause playing. Playing would break account related stuff
        _controller.PlayerService.StopTrack();
        _controller.PlayerService.ClearTracks();
        ResetNavigationView();
        FadeBackgroundTo(null);

        _preferencesView.PresentPreferences(this);
    }
    
    private void ActShowSearchBarOnActivate(SimpleAction sender, SimpleAction.ActivateSignalArgs args)
    {
        ResetNavigationView();
        
        _rootView.Push(_searchAlbums);
        _searchField.SetText(string.Empty);
        _searchField.GrabFocus();
        _searchController.StartSearch();
    }

    /// <summary>
    /// Starts the MainWindow
    /// </summary>
    public async Task StartAsync()
    {
        Console.WriteLine($"Starting window");
        _application.AddWindow(this);
        PresentWithTime(0);
        
        // Open dbus session
        await _dBusService.ConnectAsync();
        
        var startupState = await _startupController.StartAsync();
        if (startupState != StartupState.Finished)
        {
            var taskCompletionSource = new TaskCompletionSource();
            _spinner.SetVisible(false);
            var startup = StartupView.NewWithValues(_application, startupState, _startupController, taskCompletionSource);
            startup.Present(this);
            await taskCompletionSource.Task;
        }
        
        if (_controller.ConfigurationService.Get().AllowRemoteControl)
            await _controller.JellyTuneWebSocketService.StartAsync();
        
        await UpdateMainMenu();
        await RefreshLists();
    }
    
    public override void Dispose()
    {
        _controller.OnApplicationBackgroundChanged -= ControllerOnApplicationBackgroundChanged;
        _controller.ConfigurationService.OnSaved -= ConfigurationServiceOnSaved;
        _controller.PlayerService.OnPlayerStateChanged -= OnPlayerStateChanged;
        _controller.JellyTuneWebSocketService.OnActionReceived -= JellyTuneWebSocketServiceOnActionReceived;
        _searchField.OnSearchChanged -= SearchFieldOnSearchChanged;
        
        _playerController.Dispose();
        _albumController.Dispose();
        _searchController.Dispose();
        _playlistController.Dispose();
        _startupController.Dispose();
        _dBusService.Dispose();
        _queueListController.Dispose();
        base.Dispose();
    }

    public void Release()
    {
        _application.Release();
        _applicationHeld = false;
    }
}
