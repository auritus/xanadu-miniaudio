// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using Xanadu.Audio.Miniaudio.Generator.LayoutCatalog;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xunit;

namespace Xanadu.Audio.Miniaudio.Generator.Tests;

public class LayoutBuilderTests
{
    private const string Portable = "public struct ma_portable { public int a; public void* p; }";

    [Fact]
    public void StructsWithTheSameLayoutArePortable()
    {
        var layout = Create(
            [Portable, "public struct ma_signed { public int a; }"],
            [Portable, "public struct ma_signed { public uint a; }"]);

        Assert.Empty(layout.Opaque);
        Assert.Empty(layout.Unavailable);
        Assert.Empty(layout.PlatformSpecific);
    }

    [Fact]
    public void StructWithDifferentFieldSizesIsOpaque()
    {
        var layout = Create(
            ["public struct ma_handle { public int value; }"],
            ["public struct ma_handle { public long value; }"]);

        Assert.Equal([new CName("ma_handle")], layout.Opaque);
    }

    /// <summary>
    /// ma_outer embeds ma_inner by value, and ma_top embeds ma_outer: both become opaque with ma_inner.
    /// </summary>
    [Fact]
    public void StructsThatEmbedAnOpaqueStructAreOpaque()
    {
        const string Outer = "public struct ma_outer { public ma_inner inner; } public struct ma_top { public ma_outer outer; public ma_inner* p; }";

        var layout = Create(
            ["public struct ma_inner { public int value; }", Outer, Portable],
            ["public struct ma_inner { public long value; }", Outer, Portable]);

        Assert.Equal([new CName("ma_inner"), new CName("ma_outer"), new CName("ma_top")], layout.Opaque);
    }

    [Fact]
    public void StructMissingOnATargetIsUnavailable()
    {
        var layout = Create(
            [Portable, "public struct ma_windows_only { public int value; }"],
            [Portable]);

        Assert.Equal([new CName("ma_windows_only")], layout.Unavailable);
        Assert.Empty(layout.Opaque);
    }

    /// <summary>
    /// The threading types are remapped typedefs without declaration; they are opaque, and so is what embeds them.
    /// </summary>
    [Fact]
    public void PredefinedTypesAreOpaque()
    {
        const string WithMutex = "public struct ma_queue { public ma_mutex lock_; }";

        var layout = Create([WithMutex], [WithMutex], [new CName("ma_mutex")]);

        Assert.Equal([new CName("ma_mutex"), new CName("ma_queue")], layout.Opaque);
    }

    [Fact]
    public void EnumWithDifferentValuesIsAnError()
    {
        var e = Assert.Throws<LayoutException>(() => Create(
            ["public enum ma_format { ma_format_f32 = 5 }"],
            ["public enum ma_format { ma_format_f32 = 6 }"]));

        Assert.Contains(e.Errors, error => error.StartsWith("Enum ma_format has different values", StringComparison.Ordinal));
    }

    [Fact]
    public void FunctionWithDifferentSignaturesIsAnError()
    {
        var e = Assert.Throws<LayoutException>(() => Create(
            ["public static unsafe partial class Ma { public static extern int ma_tell(int* p); }"],
            ["public static unsafe partial class Ma { public static extern int ma_tell(long* p); }"]));

        Assert.Contains(e.Errors, error => error.StartsWith("ma_tell differs between targets", StringComparison.Ordinal));
    }

    private static Layout Create(string[] windows, string[] linux, CName[]? predefinedOpaqueTypes = null) =>
        new LayoutBuilder()
            .WithClangSharpOutputs(
            [
                TestOutput.Create(PlatformTarget.X86_64_PC_Windows_Msvc, windows),
                TestOutput.Create(PlatformTarget.X86_64_Unknown_Linux_Gnu, linux),
            ])
            .WithPredefinedOpaqueTypes(predefinedOpaqueTypes ?? [])
            .Create();
}
