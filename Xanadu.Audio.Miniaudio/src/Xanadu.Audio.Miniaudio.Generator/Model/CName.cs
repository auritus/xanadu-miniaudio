// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Text.Json.Serialization;
using Xanadu.Audio.Miniaudio.Generator.JsonConverters;

namespace Xanadu.Audio.Miniaudio.Generator.Model;

/// <summary>
/// Represents a name as ClangSharp declares it, e.g. <c>ma_engine</c>. The names of nested types are joined with
/// dots (<c>ma_device._Anonymous_e__Union</c>). Equality and order are ordinal.
/// </summary>
/// <param name="Value">The name as text.</param>
[JsonConverter(typeof(CNameJsonConverter))]
internal readonly record struct CName(string Value) : IComparable<CName>
{
    /// <summary>
    /// Gets a value indicating whether the name is of a type declared inside another type.
    /// </summary>
    public bool IsNested => Value.Contains('.');

    /// <inheritdoc/>
    public int CompareTo(CName other) => string.CompareOrdinal(Value, other.Value);

    #region Overrides
    /// <inheritdoc/>
    public override string ToString() => Value;
    #endregion
}
