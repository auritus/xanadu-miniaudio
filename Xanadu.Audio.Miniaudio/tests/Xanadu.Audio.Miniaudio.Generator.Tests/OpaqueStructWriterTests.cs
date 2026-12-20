// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Services;
using Xanadu.Audio.Miniaudio.Generator.Writers;
using Xunit;

namespace Xanadu.Audio.Miniaudio.Generator.Tests;

public class OpaqueStructWriterTests
{
    /// <summary>
    /// An opaque struct in the form of ClangSharp's output with C# names: a listed field, an embedded opaque struct,
    /// a pointer and an anonymous union (backend state) that the catalog does not list. The catalog and the layout keys
    /// keep the C names of the fields (<see cref="CDevice"/>).
    /// </summary>
    private const string Device =
        """
        namespace My.Audio;

        public unsafe partial struct MaDevice
        {
            [NativeTypeName("ma_uint32")]
            public uint SampleRate;

            public MaMutex StartStopLock;

            public MaContext* PContext;

            public _Anonymous_e__Union Anonymous;

            public partial struct _Anonymous_e__Union
            {
                public int Wasapi;
            }
        }
        """;

    /// <summary>
    /// The struct of <see cref="Device"/> with its C names, as the naming service sees it.
    /// </summary>
    private const string CDevice =
        "public unsafe partial struct ma_device { public uint sampleRate; public ma_mutex startStopLock; public ma_context* pContext; }";

    [Fact]
    public void LayoutFieldsCoverSizeAlignmentAndListedFields()
    {
        var writer = Create();

        Assert.Equal(
            ["MaDevice__sizeof", "MaDevice__alignof", "MaDevice__sampleRate", "MaDevice__startStopLock", "MaDevice__pContext"],
            writer.LayoutFields.Select(field => field.Key));
        Assert.Equal("offsetof(ma_device, pContext)", writer.LayoutFields[^1].Query.ToCString());
    }

    [Fact]
    public void FieldsBecomePropertiesAtNativeOffsets()
    {
        var text = TestOutput.Write(Create());

        Assert.Contains("public unsafe partial struct MaDevice", text);
        Assert.Contains("public static nuint SizeOf => (nuint)MaLayout.MaDevice__sizeof;", text);
        Assert.Contains("/// <summary>Native type <c>ma_uint32</c>.</summary>", text);
        Assert.Contains("public ref uint SampleRate", text);
        Assert.Contains("get => ref *(uint*)((byte*)Unsafe.AsPointer(ref this) + MaLayout.MaDevice__sampleRate);", text);
        Assert.Contains("public ref MaContext* PContext", text);
        Assert.DoesNotContain("Anonymous", text);
    }

    [Fact]
    public void EmbeddedOpaqueStructBecomesAPointer()
    {
        var text = TestOutput.Write(Create());

        Assert.Contains("public MaMutex* StartStopLock", text);
        Assert.Contains("get => (MaMutex*)((byte*)Unsafe.AsPointer(ref this) + MaLayout.MaDevice__startStopLock);", text);
    }

    private static OpaqueStructWriter Create() =>
        new(
            new CSharpName("MaDevice"),
            new OpaqueType(new CName("ma_device"), [new CName("sampleRate"), new CName("startStopLock"), new CName("pContext")]),
            TestOutput.Create(PlatformTarget.X86_64_PC_Windows_Msvc, Device),
            new HashSet<CSharpName> { new("MaDevice"), new("MaMutex") },
            CreateNaming());

    private static NamingService CreateNaming()
    {
        var cDevice = (BaseTypeDeclarationSyntax)SyntaxFactory.ParseMemberDeclaration(CDevice)!;

        return new NamingService([new TypeDecl(new CName("ma_device"), TypeDeclKind.Struct, cDevice)], [], []);
    }
}
