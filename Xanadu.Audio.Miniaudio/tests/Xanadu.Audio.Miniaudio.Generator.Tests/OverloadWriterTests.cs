// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using Xanadu.Audio.Miniaudio.Generator.Extensions;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Writers;
using Xunit;

namespace Xanadu.Audio.Miniaudio.Generator.Tests;

public class OverloadWriterTests
{
    /// <summary>
    /// DllImports in the form of ClangSharp's output with C# names.
    /// </summary>
    private const string MethodClass =
        """
        namespace My.Audio;

        public static unsafe partial class Ma
        {
            [DllImport("miniaudio", CallingConvention = CallingConvention.Cdecl, EntryPoint = "ma_version", ExactSpelling = true)]
            public static extern void Version([NativeTypeName("ma_uint32 *")] uint* pMajor);

            [DllImport("miniaudio", CallingConvention = CallingConvention.Cdecl, EntryPoint = "ma_sound_init_from_file", ExactSpelling = true)]
            public static extern MaResult SoundInitFromFile([NativeTypeName("const char *")] sbyte* pFilePath, [NativeTypeName("ma_uint32")] uint flags);

            [DllImport("miniaudio", CallingConvention = CallingConvention.Cdecl, EntryPoint = "ma_sound_init_from_file_w", ExactSpelling = true)]
            public static extern MaResult SoundInitFromFileW([NativeTypeName("const wchar_t *")] MaWchar* pFilePath, [NativeTypeName("ma_uint32")] uint flags);
        }
        """;

    private static readonly HashSet<string> s_enums = new(StringComparer.Ordinal) { "MaSoundFlags" };

    [Fact]
    public void OutParameterIsPinned()
    {
        var text = TestOutput.Write(Create("ma_version pMajor=out"));

        Assert.Contains("public static void Version(out uint pMajor)", text);
        Assert.Contains("pMajor = default;", text);
        Assert.Contains("fixed (uint* __pMajor = &pMajor)", text);
        Assert.Contains("Version(__pMajor);", text);
    }

    /// <summary>
    /// A string goes to the UTF-16 twin on Windows and is encoded to UTF-8 elsewhere; a flags enum is cast back.
    /// </summary>
    [Fact]
    public void StringUsesTheWideTwinOnWindows()
    {
        var overloads = Create("ma_sound_init_from_file pFilePath=string flags=MaSoundFlags");
        var text = TestOutput.Write(overloads);

        Assert.Equal(1, overloads.Count);
        Assert.Contains("public static MaResult SoundInitFromFile(string? pFilePath, MaSoundFlags flags)", text);
        Assert.Contains("if (OperatingSystem.IsWindows())", text);
        Assert.Contains("return SoundInitFromFileW((MaWchar*)__pFilePathW, (uint)flags);", text);
        Assert.Contains("using Utf8Buffer __pFilePathUtf8 = new(pFilePath, stackalloc byte[Utf8Buffer.StackSize]);", text);
        Assert.Contains("return SoundInitFromFile((sbyte*)__pFilePath, (uint)flags);", text);
    }

    [Theory]
    [InlineData("ma_does_not_exist pMajor=out", "function ma_does_not_exist does not exist")]
    [InlineData("ma_version pMinor=out", "ma_version has no parameter pMinor")]
    [InlineData("ma_sound_init_from_file flags=in", "in does not fit parameter flags of type uint")]
    [InlineData("ma_sound_init_from_file flags=MaUnknownFlags", "MaUnknownFlags does not fit parameter flags")]
    public void WrongTableEntryIsReported(string line, string message)
    {
        var e = Assert.Throws<GeneratorException>(() => Create(line));

        Assert.Contains("overloads.txt", e.Message);
        Assert.Contains(message, e.Message);
    }

    private static OverloadWriter Create(string line)
    {
        var output = TestOutput.Create(PlatformTarget.X86_64_PC_Windows_Msvc, MethodClass);

        return new OverloadWriter(
            TestOutput.MethodClassName.Value,
            OverloadTable.Parse([line], "overloads.txt"),
            output.StaticMethodClass!.GetExternMethods(),
            s_enums);
    }
}
