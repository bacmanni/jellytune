using Tmds.DBus;

namespace JellyTune.Gnome.DBus.Background;

[DBusInterface("org.freedesktop.portal.Background")]
public interface IBackgroundPortal : IDBusObject
{
    Task<string> RequestBackgroundAsync(
        string parentWindow,
        IDictionary<string, object> options);

    Task SetStatusAsync(IDictionary<string, object> options);
}