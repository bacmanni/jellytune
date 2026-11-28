using Tmds.DBus;

namespace JellyTune.Gnome.DBus.Background;

public sealed class BackgroundService : IDisposable
{
    private const string Destination = "org.freedesktop.portal.Desktop";
    private const string PortalPath = "/org/freedesktop/portal/desktop";

    private readonly Connection _connection;
    private readonly IBackgroundPortal _portal;

    public bool IsBackgroundAllowed { get; private set; }

    public BackgroundService(Connection connection)
    {
        _connection = connection;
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

        var requestPath = await _portal.RequestBackgroundAsync(string.Empty, options);
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var request = _connection.CreateProxy<IPortalRequest>(Destination, requestPath);

        IDisposable? subscription = null;

        try
        {
            subscription = await request.WatchResponseAsync(tuple =>
            {
                Console.WriteLine(tuple);
            });

            return await completion.Task;
        }
        finally
        {
            subscription?.Dispose();
        }

        return true;
    }

    public async Task SetStatusAsync(string message)
    {
        if (!IsBackgroundAllowed)
            return;

        await _portal.SetStatusAsync(
            new Dictionary<string, object>
            {
                ["message"] = message
            });
    }

    public void Dispose()
    {

    }
}
