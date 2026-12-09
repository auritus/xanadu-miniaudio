// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Buffers;
using System.Runtime.InteropServices;
using System.Text;

namespace Xanadu.Audio.Miniaudio.Bindings;

/// <summary>
/// Null-terminated UTF-8 copy of a string for a native call: in the caller's stack buffer, or in a pooled array
/// when the string does not fit. Pin it with <c>fixed</c>; a null string pins as a null pointer.
/// </summary>
internal ref struct Utf8Buffer
{
    /// <summary>
    /// Stack bytes the generated overloads reserve per string; enough for typical file paths.
    /// </summary>
    public const int StackSize = 512;

    /// <summary>
    /// Initializes a new instance of the <see cref="Utf8Buffer"/> struct with a UTF-8 copy of <paramref name="value"/>.
    /// The string is copied into <paramref name="preallocatedBuffer"/> if it fits, otherwise into a pooled array.
    /// The buffer is null-terminated. Dispose it to return the pooled array.
    /// </summary>
    /// <param name="value">The string to transform to an UTF-8 byte array.</param>
    /// <param name="preallocatedBuffer">The buffer to copy the UTF-8 string into.</param>
    public Utf8Buffer(string? value, Span<byte> preallocatedBuffer)
    {
        if (value is null)
        {
            return;
        }

        // The worst case (3 bytes per UTF-16 unit) avoids counting for short strings.
        var length = Encoding.UTF8.GetMaxByteCount(value.Length) < preallocatedBuffer.Length
            ? -1
            : Encoding.UTF8.GetByteCount(value);

        Span<byte> buffer = length < preallocatedBuffer.Length
            ? preallocatedBuffer
            : _rented = ArrayPool<byte>.Shared.Rent(length + 1);

        var written = Encoding.UTF8.GetBytes(value, buffer);

        _bytes = buffer;
        _bytes[written] = 0;
    }

    /// <summary>
    /// Gets a reference to the first byte, for <c>fixed</c>.
    /// </summary>
    /// <returns>The first byte, or a null reference for a null string (its buffer is empty), so <c>fixed</c> yields null.</returns>
    public readonly ref byte GetPinnableReference() => ref MemoryMarshal.GetReference(_bytes);

    /// <summary>
    /// Returns the pooled array, if the string did not fit the stack buffer.
    /// </summary>
    public void Dispose()
    {
        if (_rented is not null)
        {
            ArrayPool<byte>.Shared.Return(_rented);
            _rented = null;
        }
    }

    #region Implementation
    private readonly Span<byte> _bytes;
    private byte[]? _rented;
    #endregion
}
