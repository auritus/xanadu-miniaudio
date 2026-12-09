// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Runtime.InteropServices;
using Xunit;

namespace Xanadu.Audio.Miniaudio.Bindings.Tests;

public unsafe class Utf8BufferTests
{
    [Theory]
    [InlineData("")]
    [InlineData("music.flac")]
    [InlineData("tön-測試.wav")]
    public void ShortStringFitsTheStackBuffer(string value)
    {
        Assert.Equal(value, RoundTrip(value));
    }

    /// <summary>
    /// Longer than <see cref="Utf8Buffer.StackSize"/>: the bytes go to a pooled array.
    /// </summary>
    [Fact]
    public void LongStringUsesAPooledArray()
    {
        var value = new string('ä', Utf8Buffer.StackSize);

        Assert.Equal(value, RoundTrip(value));
    }

    [Fact]
    public void NullStringPinsAsNullPointer()
    {
        using Utf8Buffer buffer = new(null, stackalloc byte[Utf8Buffer.StackSize]);

        fixed (byte* p = buffer)
        {
            Assert.True(p == null);
        }
    }

    /// <summary>
    /// Encodes <paramref name="value"/> like the generated overloads and reads it back as a C string.
    /// </summary>
    private static string? RoundTrip(string value)
    {
        using Utf8Buffer buffer = new(value, stackalloc byte[Utf8Buffer.StackSize]);

        fixed (byte* p = buffer)
        {
            return Marshal.PtrToStringUTF8((nint)p);
        }
    }
}
