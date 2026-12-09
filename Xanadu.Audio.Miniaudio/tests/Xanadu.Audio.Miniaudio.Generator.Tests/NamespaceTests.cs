// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using Xanadu.Audio.Miniaudio.Generator.Model;
using Xunit;

namespace Xanadu.Audio.Miniaudio.Generator.Tests;

public class NamespaceTests
{
    [Theory]
    [InlineData("Audio")]
    [InlineData("Xanadu.Audio.Miniaudio")]
    [InlineData("_My.Company2")]
    public void ValidNamespaceIsAccepted(string value)
    {
        Assert.True(Namespace.TryCreate(value, out var @namespace));
        Assert.Equal(value, @namespace.Value);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1bad")]
    [InlineData("My..Audio")]
    [InlineData("My.Audio.")]
    [InlineData("My Audio")]
    public void InvalidNamespaceIsRejected(string? value)
    {
        Assert.False(Namespace.TryCreate(value, out _));
    }
}
