// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Represents a field of <c>MaLayout</c>.
/// </summary>
/// <param name="Key">The C# name of the field, <c>type__member</c>.</param>
/// <param name="Query">The catalog entry that the field reads.</param>
internal readonly record struct LayoutField(string Key, LayoutQuery Query);
