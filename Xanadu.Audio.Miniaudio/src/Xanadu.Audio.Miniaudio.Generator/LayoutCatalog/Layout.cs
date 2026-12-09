// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.LayoutCatalog;

/// <summary>
/// Represents the result of the layout comparison: which structs cannot have one C# layout for all targets.
/// </summary>
/// <param name="Opaque">
/// The top-level structs without C# fields. Their size, alignment and field offsets come from the native library.
/// </param>
/// <param name="Unavailable">
/// The top-level structs that are not declared on every target, so native code cannot measure them everywhere.
/// </param>
/// <param name="PlatformSpecific">
/// All platform-specific types, nested ones included.
/// </param>
internal sealed record Layout(
    IReadOnlySet<CName> Opaque,
    IReadOnlySet<CName> Unavailable,
    IReadOnlySet<CName> PlatformSpecific);
