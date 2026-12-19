using System.Runtime.InteropServices;

namespace JellyTune.Gnome.Models;

public sealed class NativeStringHashTable : IDisposable
{
    private readonly List<nint> _allocations = [];

    public GLib.HashTable Table { get; }

    public NativeStringHashTable(
        IEnumerable<KeyValuePair<string, string>> values)
    {
        Table = new GLib.HashTable(
            GLib.Internal.HashTable.New(
                GLib.Functions.StrHash,
                GLib.Functions.StrEqual));

        try
        {
            foreach (var (key, value) in values)
            {
                var keyPointer = Marshal.StringToCoTaskMemUTF8(key);
                var valuePointer = Marshal.StringToCoTaskMemUTF8(value);

                _allocations.Add(keyPointer);
                _allocations.Add(valuePointer);

                GLib.HashTable.Insert(
                    Table,
                    keyPointer,
                    valuePointer);
            }
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Table.Dispose();

        foreach (var pointer in _allocations)
            Marshal.FreeCoTaskMem(pointer);

        _allocations.Clear();
    }
}