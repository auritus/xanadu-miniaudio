// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Runtime.CompilerServices;

namespace Xanadu.Audio.Miniaudio.Bindings;

/// <summary>
/// C <c>ma_bool8</c> (a 1-byte integer, remapped in miniaudio.rsp); see <see cref="MaBool32"/>.
/// </summary>
public readonly struct MaBool8(byte value) : IEquatable<MaBool8>
{
    /// <summary>
    /// Gets a value representing <see langword="true" />.
    /// </summary>
    public static MaBool8 True { get; } = new(1);

    /// <summary>
    /// Gets a value representing <see langword="false" />.
    /// </summary>
    public static MaBool8 False { get; } = new(0);

    /// <summary>
    /// Gets the raw native value.
    /// </summary>
    public byte Value { get; } = value;

    #region Overrides
    public override bool Equals(object? obj) => obj is MaBool8 other && Equals(other);

    public override int GetHashCode() => ((bool)this).GetHashCode();

    public override string ToString() => ((bool)this).ToString();
    #endregion

    #region IEquatable<MaBool8>
    public bool Equals(MaBool8 other) => this == other;
    #endregion

    #region Operators
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator bool(MaBool8 value) => value.Value != 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator MaBool8(bool value) => new(value ? (byte)1 : (byte)0);

    public static explicit operator byte(MaBool8 value) => value.Value;

    public static explicit operator MaBool8(byte value) => new(value);

    public static bool operator ==(MaBool8 left, MaBool8 right) => (bool)left == (bool)right;

    public static bool operator !=(MaBool8 left, MaBool8 right) => !(left == right);
    #endregion
}
