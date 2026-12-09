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

        Assert.Equal(new CSharpName("pUserData"), naming.GetCSharpName(new CName("pUserData")));
        Assert.Equal(new CName("pUserData"), naming.GetCName(new CSharpName("pUserData")));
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
