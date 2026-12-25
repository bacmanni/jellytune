using System.Diagnostics;
using System.IO.Abstractions;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Mime;
using System.Text;
using Gio;
using Jellyfin.Sdk;
using JellyTune.Gnome.Helpers;
using JellyTune.Gnome.Services;
using JellyTune.Gnome.Views;
using JellyTune.Shared.Controls;
using JellyTune.Shared.Handlers;
using JellyTune.Shared.Models;
using JellyTune.Shared.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Kiota.Abstractions;
using Microsoft.Kiota.Abstractions.Authentication;
using Application = Adw.Application;
using Functions = Gio.Functions;
using Module = Gtk.Module;
using Task = System.Threading.Tasks.Task;

namespace JellyTune.Gnome;

class Program
{
    private readonly Application _application;
    private readonly IServiceProvider _serviceProvider;
    private readonly MainWindowController  _mainWindowController;
    private MainWindow? _mainWindow;
    private readonly NetworkMonitor _monitor;

    private static readonly ApplicationInfo ApplicationInfo = new()
    {
        Id = "io.github.bacmanni.jellytune",
        Developer = "Joni Bäckström",
        Email = "joni.j.backstrom@gmail.com",
        Name = "JellyTune",
        Version = "1.2.6",
        Website = "https://github.com/bacmanni/jellytune",
        IssueUrl = "https://github.com/bacmanni/jellytune/issues",
        Icon = "jellytune-icon",
        JellyFinVersion = "12.x",
        Artists = [ "Ruut Kiiskilä" ],
        Developers = [ "Joni Bäckström" ]
    };
    
    public static int Main(string[] args)
    {
        if (!SystemChecker.CheckRequirements(out string errorMessage))
        {
            ShowGraphicalError($"Error loading {ApplicationInfo.Name}", errorMessage);
            return 1;
        }
        
        try
        {
            return new Program().Run();
        }
        catch (Exception e)
        {
            Console.WriteLine(e.Message);
            Console.WriteLine($"{e.StackTrace}");
            return -1;
        }
    }

    private int Run()
    {
        return _application.RunWithSynchronizationContext([ApplicationInfo.Id ?? throw new Exception("Missing application Id")]);
    }

    private Program()
    {
        Module.Initialize();
        Adw.Module.Initialize();
        Gio.Module.Initialize();
        Secret.Module.Initialize();
        
        // This initializes template use
        GirCore.Integration.Initialize();
        
        var serviceCollection = new ServiceCollection();
        ConfigureServices(ApplicationInfo, serviceCollection);
        _serviceProvider = serviceCollection.BuildServiceProvider();
        
        var apiService = _serviceProvider.GetService<IJellyTuneApiService>();
        var playerService = _serviceProvider.GetService<IPlayerService>();
        var fileService = _serviceProvider.GetService<IFileService>();
        var configurationService = _serviceProvider.GetService<IConfigurationService>();
        var downloadService = _serviceProvider.GetService<IDownloadService>();
        var jellyTuneWebSocketService = _serviceProvider.GetService<IJellyTuneWebSocketService>();
        var favoriteService = _serviceProvider.GetService<IFavoriteService>();
        
        if (configurationService == null)
            throw new Exception("Failed to get configuration service");
            
        configurationService.Load();
        var deviceId = configurationService.Get<string>("DeviceId");

        if (deviceId == null)
            throw new Exception("Missing deviceId");
        
        var sdkClientSettings = _serviceProvider.GetRequiredService<JellyfinSdkSettings>();
        sdkClientSettings.Initialize(
            ApplicationInfo.Name ?? throw new Exception("Missing application name"),
            ApplicationInfo.Version ?? string.Empty,
            "JellyTune Gnome",
            $"jellytune-{deviceId}");
        
        var resourceFile = Path.GetFullPath(Path.GetDirectoryName(AppContext.BaseDirectory ) ?? throw new Exception("Could not get executing assembly location")) + $"/{ApplicationInfo.Id}.gresource";
        Functions.ResourcesRegister(Functions.ResourceLoad(resourceFile));
        
        if (apiService == null || playerService == null || fileService == null || downloadService == null || jellyTuneWebSocketService == null || favoriteService == null)
            throw new Exception("Failed to load required services");
        
        _monitor = Gio.Functions.NetworkMonitorGetDefault();
        _monitor.OnNetworkChanged += MonitorOnNetworkChanged;

        void MonitorOnNetworkChanged(NetworkMonitor sender, NetworkMonitor.NetworkChangedSignalArgs args)
        {
            var available = _monitor.GetNetworkAvailable();
            playerService.NetworkAvailabilityChanged(available);
        }

        _mainWindowController = new MainWindowController(apiService, jellyTuneWebSocketService, configurationService, playerService, fileService, ApplicationInfo, downloadService, favoriteService);
        
        _application = Application.New(ApplicationInfo.Id,  ApplicationFlags.FlagsNone);
        
#if DEBUG
      _application = Application.New(ApplicationInfo.Id,  ApplicationFlags.NonUnique);   
#endif
        
        _application.OnActivate += ApplicationOnActivate;
        _application.OnShutdown += ApplicationOnShutdown;

        var quitAction = SimpleAction.New("quit", null);
        quitAction.OnActivate += (_, _) =>
        {
            _ = RequestQuitAsync();
        };
        
        _application.AddAction(quitAction);
    }

    private async Task RequestQuitAsync()
    {
        // Should we show download confirmation
        if (_mainWindow != null && _mainWindowController.DownloadService.IsDownloading())
        {
            _mainWindow.Present();
            var quit = await ShowDownloadConfirmationAsync();
            
            // User clicked cancel
            if (!quit) return;
        }

        _application.Quit();
    }
    
    private async Task<bool> ShowDownloadConfirmationAsync()
    {
        var taskCompletionSource = new TaskCompletionSource<bool>();
        
        var alert = DownloadProgressAlert.NewWithValues(_mainWindowController.DownloadService);
        alert.Present(_mainWindow);
        alert.OnResponse += (dialog, signalArgs) =>
        {
            if (signalArgs.Response == "close")
            {
                _mainWindowController.DownloadService.CancelDownload();
                taskCompletionSource.SetResult(true);
            }
            else
            {
                taskCompletionSource.SetResult(false);
            }
        };

        return await taskCompletionSource.Task;
    }
    
    private void ApplicationOnActivate(Gio.Application sender, EventArgs args)
    {
        if (_mainWindow == null)
        {
            _mainWindow = MainWindow.NewWithValues(_mainWindowController, _application);
            _ = _mainWindow.StartAsync();
            return;
        }

        if (_mainWindow.IsApplicationHeld)
            _mainWindow.Release();
        
        Console.WriteLine("Present window");
        _mainWindow.Present();
    }
    
    private void ApplicationOnShutdown(Gio.Application sender, EventArgs args)
    {
        if (_mainWindow != null)
        {
            var screenSize = _mainWindow.GetScreenSize();
            _mainWindowController.UpdateWindowSize(screenSize.Item1, screenSize.Item2);
        }

        _mainWindowController.JellyTuneApiService.LogoutAsync();
        _mainWindow?.Dispose();
        _mainWindowController.Dispose();

        if (_serviceProvider is IAsyncDisposable asyncDisposable)
        {
            asyncDisposable.DisposeAsync();
        }
        else if (_serviceProvider is IDisposable disposable)
        {
            disposable.Dispose();
        }
    }

    private void ConfigureServices(ApplicationInfo applicationInfo, IServiceCollection serviceCollection)
    {
        // Basic http client
        serviceCollection.AddHttpClient("Default", c =>
            {
                c.Timeout = TimeSpan.FromSeconds(10);
                c.DefaultRequestHeaders.UserAgent.Add(
                    new ProductInfoHeaderValue(
                        applicationInfo.Name != null ? applicationInfo.Name : throw new Exception("Missing application name"),
                        applicationInfo.Version));
                c.DefaultRequestHeaders.Accept.Add(
                    new MediaTypeWithQualityHeaderValue(MediaTypeNames.Application.Json, 1.0));
                c.DefaultRequestHeaders.Accept.Add(
                    new MediaTypeWithQualityHeaderValue("*/*", 0.8));
            })
            .ConfigurePrimaryHttpMessageHandler(_ => new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                RequestHeaderEncodingSelector = (_, _) => Encoding.UTF8,
            }).AddHttpMessageHandler<HttpClientExceptionHandler>();

        // Logging
        serviceCollection.AddTransient<HttpClientExceptionHandler>();
        
        // Jellyfin sdk related
        serviceCollection.AddSingleton<JellyfinSdkSettings>();
        serviceCollection.AddSingleton<IAuthenticationProvider, JellyfinAuthenticationProvider>();
        serviceCollection.AddScoped<IRequestAdapter, JellyfinRequestAdapter>(s => new JellyfinRequestAdapter(
            s.GetRequiredService<IAuthenticationProvider>(),
            s.GetRequiredService<JellyfinSdkSettings>(),
            s.GetRequiredService<IHttpClientFactory>().CreateClient("Default")));
        serviceCollection.AddScoped<JellyfinApiClient>();
        
        // Project related
        serviceCollection.AddSingleton<IConfigurationService, ConfigurationService>(
            serviceProvider => new ConfigurationService(keyringService: serviceProvider.GetRequiredService<IKeyringService>(), fileSystem: serviceProvider.GetRequiredService<IFileSystem>(), applicationInfo: applicationInfo, GLib.Functions.GetUserConfigDir(), GLib.Functions.GetUserCacheDir())
        );
        
        serviceCollection.AddSingleton<IFileSystem, FileSystem>();
        serviceCollection.AddSingleton<IDownloadService, DownloadService>();
        serviceCollection.AddSingleton<IJellyTuneApiService, JellyTuneApiService>();
        serviceCollection.AddSingleton<IPlayerService, PlayerService>();
        serviceCollection.AddSingleton<IFileService, FileService>();
        serviceCollection.AddSingleton<IFavoriteService, FavoritesService>();
        serviceCollection.AddSingleton<IJellyTuneWebSocketService, JellyTuneWebSocketService>(serviceProvider => new JellyTuneWebSocketService(serviceProvider.GetRequiredService<IConfigurationService>(), serviceProvider.GetRequiredService<IJellyTuneApiService>(), serviceProvider.GetRequiredService<IPlayerService>(),applicationInfo));
        serviceCollection.AddSingleton<IKeyringService, KeyringService>(serviceProvider => new KeyringService(applicationInfo));
        serviceCollection.AddSingleton<MainWindowController>();
    }
    
    private static void ShowGraphicalError(string title, string message)
    {
        // 1. Try Zenity (GNOME, GTK, XFCE, and most AppImage host systems)
        try
        {
            var psi = new ProcessStartInfo("zenity")
            {
                Arguments = $"--error --title=\"{EscapeQuotes(title)}\" --text=\"{EscapeQuotes(message)}\"",
                UseShellExecute = false
            };
            Process.Start(psi);
            return;
        }
        catch
        {
            // ignored
        }

        // 2. Try KDialog (KDE Plasma environments)
        try
        {
            var psi = new ProcessStartInfo("kdialog")
            {
                Arguments = $"--title \"{EscapeQuotes(title)}\" --error \"{EscapeQuotes(message)}\"",
                UseShellExecute = false
            };
            Process.Start(psi);
            return;
        }
        catch
        {
            // ignored
        }

        // 3. Final Fallback: Standard Console Error (e.g. headless servers or minimal containers)
        Console.Error.WriteLine($"[{title}]\n{message}");
    }

    private static string EscapeQuotes(string input)
    {
        return input.Replace("\"", "\\\"");
    }
}