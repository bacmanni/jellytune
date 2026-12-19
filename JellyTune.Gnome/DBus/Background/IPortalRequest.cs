using Tmds.DBus;

namespace JellyTune.Gnome.DBus.Background;

[DBusInterface("org.freedesktop.portal.Request")]
public interface IPortalRequest : IDBusObject
{
    Task<IDisposable> WatchResponseAsync(
        Action<(uint Response, IDictionary<string, object> Results)> handler,
        Action<Exception>? onError = null);

    Task CloseAsync();
}