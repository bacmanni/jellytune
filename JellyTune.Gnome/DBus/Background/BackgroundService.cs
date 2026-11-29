using Tmds.DBus;

namespace JellyTune.Gnome.DBus.Background;

public sealed class BackgroundService : IDisposable
{
    private const string Destination = "org.freedesktop.portal.Desktop";
    private const string PortalPath = "/org/freedesktop/portal/desktop";

    private readonly Connection _connection;
    private readonly string _localName;
    private readonly IBackgroundPortal _portal;
    private  bool? _backgroundAllowed;
    private Task<bool>? _backgroundPermissionTask;

    public BackgroundService(Connection connection, string localName)
    {
        _connection = connection;
        _localName = localName;
        _portal = _connection.CreateProxy<IBackgroundPortal>(Destination, PortalPath);
    }

    public async Task<bool> RequestBackgroundAsync(string reason)
    {
        var token = $"jellytune_{Guid.NewGuid():N}";

        var options = new Dictionary<string, object>
        {
            ["handle_token"] = token,
            ["reason"] = reason
        };

        // We need to build request path before, so that response is fired
        var sender = _localName.TrimStart(':').Replace('.', '_');
        var requestPath = $"/org/freedesktop/portal/desktop/request/{sender}/{token}";

        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = _connection.CreateProxy<IPortalRequest>(Destination, requestPath);

        using var subscription = await request.WatchResponseAsync(tuple =>
        {
            var allowed = tuple.Response == 0 && tuple.Results.TryGetValue("background", out var value) && value is bool background && background;
            completion.TrySetResult(allowed);
        });
        
        await _portal.RequestBackgroundAsync(string.Empty, options);
        return await completion.Task;
    }

    public async Task RegisterApplicationAsync()
    {
        try
        {
            var registry = _connection.CreateProxy<IHostPortalRegistry>("org.freedesktop.portal.Desktop", "/org/freedesktop/portal/desktop");
            await registry.RegisterAsync("io.github.bacmanni.jellytune", new Dictionary<string, object>());
        }
        catch (Exception e)
        {
            Console.WriteLine(e);
            throw;
        }
    }
    
    public async Task SetStatusAsync(string message)
    {
        await _portal.SetStatusAsync(
            new Dictionary<string, object>
            {
                ["message"] = message
            });
    }

    private async Task<bool> EnsureBackgroundAllowedAsync()
    {
        if (_backgroundAllowed.HasValue)
            return _backgroundAllowed.Value;

        if (_backgroundPermissionTask != null)
            return await _backgroundPermissionTask;

        try
        {
            _backgroundPermissionTask = RequestBackgroundAsync("Allow JellyTune to continue playing music when its window is closed.");
            _backgroundAllowed = await _backgroundPermissionTask;
            return _backgroundAllowed.Value;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Background permission request failed: {ex}");
            return false;
        }
        finally
        {
            _backgroundPermissionTask = null;
        }
    }
    
    public void Dispose()
    {

    }
}
