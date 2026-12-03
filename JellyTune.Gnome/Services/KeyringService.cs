using System.Runtime.InteropServices;
using GLib;
using JellyTune.Gnome.Models;
using JellyTune.Shared.Models;
using JellyTune.Shared.Services;

namespace JellyTune.Gnome.Services;

public class KeyringService : IKeyringService
{
    private readonly string SchemaName;
    private readonly string Label = "JellyTune credentials";

    public KeyringService(ApplicationInfo  applicationInfo)
    {
        SchemaName = applicationInfo.Id;
    }
    
    private Secret.Schema CreateSchema()
    {
        using var attributes = new GLib.HashTable(
            GLib.Internal.HashTable.New(
                GLib.Functions.StrHash,
                GLib.Functions.StrEqual));

        var serverKey = Marshal.StringToCoTaskMemUTF8("server");
        var usernameKey = Marshal.StringToCoTaskMemUTF8("username");

        try
        {
            GLib.HashTable.Insert(
                attributes,
                serverKey,
                (nint)(int)Secret.SchemaAttributeType.String);

            GLib.HashTable.Insert(
                attributes,
                usernameKey,
                (nint)(int)Secret.SchemaAttributeType.String);

            return Secret.Schema.New(
                SchemaName,
                Secret.SchemaFlags.None,
                attributes);
        }
        finally
        {
            Marshal.FreeCoTaskMem(serverKey);
            Marshal.FreeCoTaskMem(usernameKey);
        }
    }
    
    private NativeStringHashTable CreateAttributes(
        string server,
        string username)
    {
        return new NativeStringHashTable(
        [
            new("server", server),
            new("username", username)
        ]);
    }

    public void StorePasswordAsync(string server, string username, string password)
    {
        using var schema = CreateSchema();
        using var attributes = CreateAttributes(server, username);

        Secret.Functions.PasswordStoreSync(
            schema,
            attributes.Table,
            null,
            Label,
            password,
            null);
    }

    public string? GetPasswordAsync(string server, string username)
    {
        using var schema = CreateSchema();
        using var attributes = CreateAttributes(server, username);

        return Secret.Functions.PasswordLookupSync(
            schema,
            attributes.Table,
            null);
    }

    public void DeletePasswordAsync(string server, string username)
    {
        using var schema = CreateSchema();
        using var attributes = CreateAttributes(server, username);
        
        Secret.Functions.PasswordClearSync(
            schema,
            attributes.Table,
            null);
    }
}