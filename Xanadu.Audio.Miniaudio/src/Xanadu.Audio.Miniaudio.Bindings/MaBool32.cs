// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Runtime.CompilerServices;

namespace Xanadu.Audio.Miniaudio.Bindings;

/// <summary>
/// C <c>ma_bool32</c> (a 4-byte integer, remapped in miniaudio.rsp). Converts implicitly to and from <see cref="bool"/>,
/// so <c>if (Ma.SoundAtEnd(sound))</c> and <c>config.noDevice = true</c> work. Any non-zero value is true.
/// </summary>
public readonly struct MaBool32(uint value) : IEquatable<MaBool32>
{
    /// <summary>
    /// Gets a value representing <see langword="true" />.
    /// </summary>
    public static MaBool32 True { get; } = new(1);

    /// <summary>
    /// Gets a value representing <see langword="false" />.
    /// </summary>
    public static MaBool32 False { get; } = new(0);

    /// <summary>
    /// Gets the raw native value.
    /// </summary>
    public uint Value { get; } = value;

    #region Overrides
    public override bool Equals(object? obj) => obj is MaBool32 other && Equals(other);

    public override int GetHashCode() => ((bool)this).GetHashCode();

    public override string ToString() => ((bool)this).ToString();
    #endregion

    #region IEquatable<MaBool32>
    public bool Equals(MaBool32 other) => this == other;
    #endregion

    #region Operators
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator bool(MaBool32 value) => value.Value != 0;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static implicit operator MaBool32(bool value) => new(value ? 1u : 0u);

    public static explicit operator uint(MaBool32 value) => value.Value;

    public static explicit operator MaBool32(uint value) => new(value);

    public static bool operator ==(MaBool32 left, MaBool32 right) => (bool)left == (bool)right;

    public static bool operator !=(MaBool32 left, MaBool32 right) => !(left == right);
    #endregion
}
