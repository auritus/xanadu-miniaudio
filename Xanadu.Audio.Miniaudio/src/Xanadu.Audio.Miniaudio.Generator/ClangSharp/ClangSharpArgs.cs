// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.ClangSharp;

/// <summary>
/// Creates the ClangSharp options of a single run, in addition to the shared settings in miniaudio.rsp.
/// </summary>
internal static class ClangSharpArgs
{
    /// <summary>
    /// Creates options that map each type to itself. ClangSharp then keeps the typedef names instead of resolving them
    /// to the underlying types, which differ between platforms (e.g. <c>ma_mutex</c>).
    /// </summary>
    /// <param name="names">The C names of the types.</param>
    /// <returns>The options.</returns>
    public static string[] RemapSelf(IEnumerable<CName> names) =>
        ["--remap", .. names.Select(name => $"{name.Value}={name.Value}")];

    /// <summary>
    /// Creates options that rename C names to C# names and mark flags enums with <c>[Flags]</c>.
    /// </summary>
    /// <param name="renames">The C# name of each renamed C name.</param>
    /// <param name="flagsEnums">The C# names of the enums that are bit sets.</param>
    /// <returns>The options, sorted so that the response file does not change between runs.</returns>
    public static string[] Remap(
        IEnumerable<KeyValuePair<CName, CSharpName>> renames,
        IEnumerable<CSharpName> flagsEnums)
    {
        var flagsEnumNames = flagsEnums
            .Select(name => name.Value)
            .Order(StringComparer.Ordinal)
            .ToArray();

        return
        [
            "--remap", .. renames
                .Select(rename => $"{rename.Key.Value}={rename.Value.Value}")
                .Order(StringComparer.Ordinal),
            "--with-attribute", .. flagsEnumNames.Select(name => $"{name}=Flags"),
            "--with-using", .. flagsEnumNames.Select(name => $"{name}=System"),
        ];
    }
}
