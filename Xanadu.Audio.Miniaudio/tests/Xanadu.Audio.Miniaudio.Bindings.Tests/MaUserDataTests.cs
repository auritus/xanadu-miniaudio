// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using Xunit;

namespace Xanadu.Audio.Miniaudio.Bindings.Tests;

public unsafe class MaUserDataTests
{
    [Fact]
    public void FromNativePointerReturnsTheState()
    {
        var state = new object();

        using var userData = new MaUserData<object>(state);

        void* pointer = userData;

        Assert.True(pointer != null);
        Assert.Same(state, userData.State);
        Assert.Same(state, MaUserData<object>.FromNativePointer(pointer));
    }

    /// <summary>
    /// Dispose releases the handle once; afterwards the pointer is null.
    /// </summary>
    [Fact]
    public void DisposeTwiceReleasesTheHandleOnce()
    {
        var userData = new MaUserData<object>(new object());

        userData.Dispose();
        userData.Dispose();

        Assert.Equal(0, (nint)userData);
    }
}
