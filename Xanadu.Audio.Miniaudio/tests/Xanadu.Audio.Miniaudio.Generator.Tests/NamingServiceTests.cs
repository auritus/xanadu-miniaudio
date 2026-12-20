// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Linq;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Services;
using Xunit;

namespace Xanadu.Audio.Miniaudio.Generator.Tests;

public class NamingServiceTests
{
    [Fact]
    public void TypesBecomePascalCase()
    {
        var naming = Create(types: ["public struct ma_engine { }", "public struct ma_IMMNotificationClient { }"]);

        Assert.Equal(new CSharpName("MaEngine"), naming.GetCSharpName(new CName("ma_engine")));
        Assert.Equal(new CSharpName("MaIMMNotificationClient"), naming.GetCSharpName(new CName("ma_IMMNotificationClient")));
        Assert.Equal(new CName("ma_engine"), naming.GetCName(new CSharpName("MaEngine")));
    }

    [Fact]
    public void ExtraTypesAreRenamedWithoutDeclaration()
    {
        var naming = Create(extraTypes: ["ma_mutex"]);

        Assert.Equal(new CSharpName("MaMutex"), naming.GetCSharpName(new CName("ma_mutex")));
    }

    [Fact]
    public void FunctionsDropThePrefix()
    {
        var naming = Create(functions: ["ma_engine_init", "ma_version"]);

        Assert.Equal(new CSharpName("EngineInit"), naming.GetCSharpName(new CName("ma_engine_init")));
        Assert.Equal(new CSharpName("Version"), naming.GetCSharpName(new CName("ma_version")));
        Assert.Equal(new CName("ma_version"), naming.GetCName(new CSharpName("Version")));
    }

    [Fact]
    public void EnumMembersDropTheSharedWords()
    {
        var naming = Create(types:
        [
            "public enum ma_format { ma_format_unknown, ma_format_f32 }",
            "public enum ma_result { MA_SUCCESS, MA_INVALID_ARGS }",
            "public enum ma_standard_sample_rate { ma_standard_sample_rate_48000, ma_standard_sample_rate_44100 }",
        ]);

        Assert.Equal(new CSharpName("F32"), naming.GetCSharpName(new CName("ma_format_f32")));
        Assert.Equal(new CSharpName("InvalidArgs"), naming.GetCSharpName(new CName("MA_INVALID_ARGS")));
        // A name cannot start with a digit: the last shared word stays.
        Assert.Equal(new CSharpName("Rate48000"), naming.GetCSharpName(new CName("ma_standard_sample_rate_48000")));
    }

    [Fact]
    public void NamesWithoutRenameStayUnchanged()
    {
        var naming = Create();

        Assert.Equal(new CSharpName("MA_VERSION_MAJOR"), naming.GetCSharpName(new CName("MA_VERSION_MAJOR")));
        Assert.Equal(new CName("MA_VERSION_MAJOR"), naming.GetCName(new CSharpName("MA_VERSION_MAJOR")));
    }

    [Fact]
    public void FieldsBecomePascalCaseByQualifiedName()
    {
        var naming = Create(types:
        [
            "public struct ma_device_config { public void* pUserData; public uint channelsIn; }",
            "public struct ma_decoder { public void* _pHeap; public int @lock; }",
        ]);
        var config = new CName("ma_device_config");
        var decoder = new CName("ma_decoder");

        Assert.Equal(new CSharpName("PUserData"), naming.GetCSharpName(new CName("ma_device_config.pUserData")));
        Assert.Equal(new CSharpName("ChannelsIn"), naming.GetFieldCSharpName(config, new CName("channelsIn")));
        Assert.Equal(new CSharpName("PHeap"), naming.GetFieldCSharpName(decoder, new CName("_pHeap")));
        Assert.Equal(new CSharpName("Lock"), naming.GetFieldCSharpName(decoder, new CName("lock")));
        Assert.Equal(new CName("_pHeap"), naming.GetFieldCName(decoder, new CSharpName("PHeap")));
        // A parameter with the name of a field keeps it: the field is renamed by its qualified name only.
        Assert.False(naming.CNameToCSharpNameMap.ContainsKey(new CName("pUserData")));
    }

    [Fact]
    public void FieldsOfAnonymousRecordsAreRenamedThroughTheRecordName()
    {
        var naming = Create(types:
        [
            """
            public struct ma_device
            {
                [NativeTypeName("__AnonymousRecord_miniaudio_L10_C5")]
                public _playback_e__Struct playback;

                [NativeTypeName("__AnonymousRecord_miniaudio_L20_C5")]
                public _Anonymous_e__Union Anonymous;

                public partial struct _playback_e__Struct
                {
                    public uint channels;
                }

                public partial struct _Anonymous_e__Union
                {
                    public int wasapi;
                }
            }
            """,
        ]);

        Assert.Equal(new CSharpName("Playback"), naming.GetCSharpName(new CName("ma_device.playback")));
        Assert.Equal(
            new CSharpName("Channels"),
            naming.GetCSharpName(new CName("ma_device.__AnonymousRecord_miniaudio_L10_C5.channels")));
        Assert.Equal(
            new CSharpName("Wasapi"),
            naming.GetCSharpName(new CName("ma_device.__AnonymousRecord_miniaudio_L20_C5.wasapi")));
        // ClangSharp's own member for the unnamed union keeps its name.
        Assert.False(naming.CNameToCSharpNameMap.ContainsKey(new CName("ma_device.Anonymous")));
    }

    [Fact]
    public void FieldsOfAnonymousRecordArraysAreRenamedThroughTheRecordName()
    {
        var naming = Create(types:
        [
            """
            public struct ma_device_info
            {
                [NativeTypeName("struct (anonymous struct at externals/miniaudio/miniaudio.h:7093:5)[64]")]
                public _nativeDataFormats_e__FixedBuffer nativeDataFormats;

                public partial struct _nativeDataFormats_e__Struct
                {
                    public uint sampleRate;
                }

                public partial struct _nativeDataFormats_e__FixedBuffer
                {
                    public _nativeDataFormats_e__Struct e0;
                }
            }
            """,
        ]);

        Assert.Equal(new CSharpName("NativeDataFormats"), naming.GetCSharpName(new CName("ma_device_info.nativeDataFormats")));
        Assert.Equal(
            new CSharpName("SampleRate"),
            naming.GetCSharpName(new CName("ma_device_info.__AnonymousRecord_miniaudio_L7093_C5.sampleRate")));
    }

    [Fact]
    public void FieldsThatClashAfterRenamingAreReported()
    {
        var e = Assert.Throws<GeneratorException>(() => Create(types:
        [
            "public struct ma_foo { public void* pHeap; public void* _pHeap; }",
            "public struct ma_bar { public int free; }",
            "public struct ma_baz { public int maBaz; }",
        ]));

        Assert.Contains("ma_foo._pHeap and ma_foo.pHeap both become PHeap.", e.Message);
        Assert.Contains("ma_bar.free and a generated member both become Free.", e.Message);
        Assert.Contains("ma_baz.maBaz and the struct name both become MaBaz.", e.Message);
    }

    [Fact]
    public void PromotedFieldsClashWithTheFieldsOfTheOuterStruct()
    {
        var e = Assert.Throws<GeneratorException>(() => Create(types:
        [
            """
            public struct ma_foo
            {
                public int format;

                [NativeTypeName("__AnonymousRecord_miniaudio_L10_C5")]
                public _Anonymous_e__Union Anonymous;

                public partial struct _Anonymous_e__Union
                {
                    public int _format;
                }
            }
            """,
        ]));

        Assert.Contains(
            "ma_foo.__AnonymousRecord_miniaudio_L10_C5._format and ma_foo.format both become Format.",
            e.Message);
    }

    [Fact]
    public void NestedTypesAreNotRenamed()
    {
        var nested = new TypeDecl(new CName("ma_device._Anonymous_e__Union"), TypeDeclKind.Struct, Parse("public struct _Anonymous_e__Union { }"));
        var naming = new NamingService([nested], [], []);

        Assert.Empty(naming.CNameToCSharpNameMap);
    }

    [Fact]
    public void ConflictingNamesAreReported()
    {
        var e = Assert.Throws<GeneratorException>(() => Create(types: ["public struct ma_foo { }", "public struct MA_FOO { }"]));

        Assert.Contains("ma_foo", e.Message);
        Assert.Contains("MA_FOO", e.Message);
        Assert.Contains("MaFoo", e.Message);
    }

    private static NamingService Create(string[]? types = null, string[]? functions = null, string[]? extraTypes = null) =>
        new(
            (types ?? []).Select(Parse).Select(syntax => new TypeDecl(
                new CName(syntax.Identifier.ValueText),
                syntax is EnumDeclarationSyntax ? TypeDeclKind.Enum : TypeDeclKind.Struct,
                syntax)),
            (functions ?? []).Select(name => new CName(name)),
            (extraTypes ?? []).Select(name => new CName(name)));

    private static BaseTypeDeclarationSyntax Parse(string declaration) =>
        (BaseTypeDeclarationSyntax)SyntaxFactory.ParseMemberDeclaration(declaration)!;
}
