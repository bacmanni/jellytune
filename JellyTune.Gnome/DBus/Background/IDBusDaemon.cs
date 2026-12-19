using Tmds.DBus;

namespace JellyTune.Gnome.DBus.Background;

[DBusInterface("org.freedesktop.DBus")]
public interface IDBusDaemon : IDBusObject
{
    Task<string> GetNameOwnerAsync(string name);
}