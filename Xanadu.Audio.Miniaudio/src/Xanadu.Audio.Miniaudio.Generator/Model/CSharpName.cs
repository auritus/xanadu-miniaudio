// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;

namespace Xanadu.Audio.Miniaudio.Generator.Model;

/// <summary>
/// Represents a name in the generated C# code, e.g. <c>MaEngine</c>. Equality and order are ordinal.
/// </summary>
/// <param name="Value">The name as text.</param>
internal readonly record struct CSharpName(string Value) : IComparable<CSharpName>
{
    /// <inheritdoc/>
    public int CompareTo(CSharpName other) => string.CompareOrdinal(Value, other.Value);

    #region Overrides
    /// <inheritdoc/>
    public override string ToString() => Value;
    #endregion
}
