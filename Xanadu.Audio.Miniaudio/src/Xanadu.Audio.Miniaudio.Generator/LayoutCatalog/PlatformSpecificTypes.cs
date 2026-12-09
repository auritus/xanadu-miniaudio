// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.LayoutCatalog;

/// <summary>
/// Provides miniaudio's threading types. They wrap a <c>HANDLE</c> on Windows and pthread types elsewhere, so they
/// are always opaque.
/// </summary>
internal static class PlatformSpecificTypes
{
    /// <summary>
    /// Gets the C names of the threading types.
    /// </summary>
    /// <remarks>
    /// On some targets these types are typedefs. Every ClangSharp run maps them to themselves (see
    /// <see cref="ClangSharp.ClangSharpArgs.RemapSelf"/>), so the output keeps the names instead of the underlying types.
    /// </remarks>
    public static IReadOnlyList<CName> Names { get; } =
    [
        new("ma_mutex"),
        new("ma_thread"),
        new("ma_event"),
        new("ma_semaphore"),
    ];
}
