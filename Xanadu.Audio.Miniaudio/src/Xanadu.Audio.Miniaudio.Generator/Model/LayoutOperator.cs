// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

namespace Xanadu.Audio.Miniaudio.Generator.Model;

/// <summary>
/// Specifies what a catalog entry measures.
/// </summary>
internal enum LayoutOperator
{
    /// <summary>
    /// The size of a type, <c>sizeof(type)</c>.
    /// </summary>
    Sizeof,

    /// <summary>
    /// The alignment of a type, <c>alignof(type)</c>.
    /// </summary>
    Alignof,

    /// <summary>
    /// The offset of a field, <c>offsetof(type, field)</c>.
    /// </summary>
    OffsetOf,
}
