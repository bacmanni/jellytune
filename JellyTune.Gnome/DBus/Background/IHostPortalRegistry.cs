namespace JellyTune.Gnome.DBus.Background;

using Tmds.DBus;

[DBusInterface("org.freedesktop.host.portal.Registry")]
public interface IHostPortalRegistry : IDBusObject
{
    Task RegisterAsync(
        string appId,
        IDictionary<string, object> options);
}