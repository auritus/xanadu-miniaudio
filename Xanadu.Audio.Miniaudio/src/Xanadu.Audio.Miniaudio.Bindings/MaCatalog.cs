// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Frozen;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Xanadu.Audio.Miniaudio.Bindings;

/// <summary>
/// The layout catalog of the native library xanadu-miniaudio: <c>sizeof</c>, <c>alignof</c> and <c>offsetof</c> of
/// miniaudio's public structs as compiled for the current platform, by name, e.g. <c>sizeof(ma_device)</c> or
/// <c>offsetof(ma_device, pUserData)</c>. The entries come from the export <c>xma_get_catalog</c>.
/// </summary>
/// <remarks>
/// The opaque structs (<see cref="MaDevice"/>, ...) read their size and field offsets from here once,
/// at first use. A library built from plain miniaudio has no catalog; the bindings need xanadu-miniaudio
/// with the additional <c>xma_get_catalog</c> export.
/// </remarks>
internal static unsafe class MaCatalog
{
    /// <summary>
    /// Gets all entries of the catalog.
    /// </summary>
    public static IReadOnlyDictionary<string, nuint> Entries => s_entries;

    /// <summary>
    /// Gets the value of the entry <paramref name="name"/>, e.g. <c>sizeof(ma_device)</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">The native library has no such entry.</exception>
    public static nuint Get(string name) =>
        s_entries.TryGetValue(name, out nuint value)
            ? value
            : throw new InvalidOperationException(
                $"The layout catalog of {MaLibrary.Name} has no entry \"{name}\". The native library was built from another " +
                "catalog than these bindings; rebuild it from xanadu-miniaudio/.");

    #region Implementation
    private readonly static FrozenDictionary<string, nuint> s_entries = Load();

    private static FrozenDictionary<string, nuint> Load()
    {
        var getCatalog = (delegate* unmanaged[Cdecl]<nuint*, Entry*>)MaLibrary.GetExport("xma_get_catalog");

        if (getCatalog == null)
        {
            throw new EntryPointNotFoundException(
                $"{MaLibrary.Name} does not export xma_get_catalog. Build it from xanadu-miniaudio/, not from miniaudio alone.");
        }

        var count = new nuint(0);
        var entries = getCatalog(&count);
        var result = new Dictionary<string, nuint>((int)count, StringComparer.Ordinal);

        for (var i = 0u; i < count; i++)
        {
            result[Marshal.PtrToStringUTF8((nint)entries[i].Name)!] = entries[i].Value;
        }

        return result.ToFrozenDictionary(StringComparer.Ordinal);
    }
    #endregion

    #region Entry
    // CS0649: Field is never assigned to, and will always have its default value 0
#pragma warning disable CS0649
    private readonly struct Entry
    {
        public readonly byte* Name;
        public readonly nuint Value;
    }
#pragma warning restore CS0649
    #endregion
}
