// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Linq;
using System.Numerics;
using System.Runtime.InteropServices;
using Xunit;

namespace Xanadu.Audio.Miniaudio.Bindings.Tests;

public unsafe class LayoutTests
{
    /// <summary>
    /// The C# structs come from the primary generation target. On every platform where this test runs, their
    /// size and every field offset must equal what the C compiler produced for the native library's catalog.
    /// </summary>
    [Fact]
    public void PortableStructsMatchNativeCatalog()
    {
        // Larger than any portable struct, so field addresses stay inside the buffer.
        const int BufferSize = 1 << 20;
        byte* buffer = (byte*)NativeMemory.AllocZeroed(BufferSize);
        nint[] managed;
        try
        {
            managed = LayoutData.Managed(buffer);
        }
        finally
        {
            NativeMemory.Free(buffer);
        }

        string[] mismatches = Enumerable.Range(0, LayoutData.Names.Length)
            .Select(i => (Name: LayoutData.Names[i], Managed: managed[i], Found: MaCatalog.Entries.TryGetValue(LayoutData.Names[i], out nuint native), Native: native))
            .Where(e => !e.Found || (nint)e.Native != e.Managed)
            .Select(e => e.Found ? $"{e.Name}: native {e.Native}, managed {e.Managed}" : $"{e.Name}: not in the catalog")
            .ToArray();
        Assert.True(mismatches.Length == 0, string.Join(Environment.NewLine, mismatches));
    }

    [Fact]
    public void OpaqueStructsHaveNativeSizeAndAlignment()
    {
        Assert.True(MaDevice.SizeOf > 1000);
        Assert.True(MaContext.SizeOf > 100);
        Assert.True(BitOperations.IsPow2(MaDevice.AlignOf));
        Assert.True(MaMutex.SizeOf >= (nuint)sizeof(nint));
        Assert.Equal(MaCatalog.Get("sizeof(ma_device)"), MaDevice.SizeOf);
    }

    /// <summary>
    /// Portable structs have the same allocation members as opaque ones: managed size, native alignment.
    /// </summary>
    [Fact]
    public void PortableStructsAllocateAlignedZeroedMemory()
    {
        Assert.Equal((nuint)sizeof(MaEngine), MaEngine.SizeOf);
        Assert.Equal(MaCatalog.Get("alignof(ma_engine)"), MaEngine.AlignOf);

        MaEngine* engine = MaEngine.Alloc();

        try
        {
            Assert.Equal(0u, (nuint)engine % MaEngine.AlignOf);
            Assert.All(new ReadOnlySpan<byte>(engine, (int)MaEngine.SizeOf).ToArray(), b => Assert.Equal(0, b));
        }
        finally
        {
            MaEngine.Free(engine);
        }
    }

    [Fact]
    public void MissingCatalogEntryNamesTheEntry()
    {
        var e = Assert.Throws<InvalidOperationException>(() => MaCatalog.Get("sizeof(ma_does_not_exist)"));
        Assert.Contains("sizeof(ma_does_not_exist)", e.Message);
    }
}
