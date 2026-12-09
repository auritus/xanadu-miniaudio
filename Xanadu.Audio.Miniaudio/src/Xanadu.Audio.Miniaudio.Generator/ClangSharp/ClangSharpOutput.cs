// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.Extensions;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.ClangSharp;

/// <summary>
/// Represents the parsed C# files of one ClangSharp run.
/// </summary>
/// <remarks>
/// The declarations are keyed by their names in the output. In a run with renames these are C# names; look up types
/// with <see cref="GetTypeDeclOrDefault(CSharpName)"/> there.
/// </remarks>
internal sealed class ClangSharpOutput
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ClangSharpOutput"/> class from parsed files.
    /// </summary>
    /// <param name="platformTarget">The target that ClangSharp generated the files for.</param>
    /// <param name="syntaxTrees">The parsed files; <see cref="SyntaxTree.FilePath"/> names each file.</param>
    /// <param name="staticMethodClassName">The name of the class with the static P/Invoke methods.</param>
    public ClangSharpOutput(
        PlatformTarget platformTarget,
        IEnumerable<SyntaxTree> syntaxTrees,
        CSharpName staticMethodClassName)
    {
        PlatformTarget = platformTarget;

        var files = new List<string>();

        foreach (var syntaxTree in syntaxTrees)
        {
            var unit = syntaxTree.GetCompilationUnitRoot();

            files.Add(syntaxTree.FilePath);

            foreach (var member in unit.Members.SelectMany(member => member is BaseNamespaceDeclarationSyntax ns ? ns.Members : [member]))
            {
                switch (member)
                {
                    case ClassDeclarationSyntax classSyntax when classSyntax.Identifier.ValueText == staticMethodClassName.Value:
                        StaticMethodClass = classSyntax;
                        AddMethodClassMembers(classSyntax);
                        break;

                    case BaseTypeDeclarationSyntax typeSyntax:
                        AddType(typeSyntax, null);
                        break;
                }
            }
        }

        Files = files;
    }

    /// <summary>
    /// Parses the C# files in a folder, in ordinal order of their names.
    /// </summary>
    /// <param name="platformTarget">The target that ClangSharp generated the files for.</param>
    /// <param name="directory">The folder with the generated files.</param>
    /// <param name="staticMethodClassName">The name of the class with the static P/Invoke methods.</param>
    /// <returns>The parsed output.</returns>
    public static ClangSharpOutput Load(
        PlatformTarget platformTarget,
        DirectoryInfo directory,
        CSharpName staticMethodClassName)
    {
        var options = new CSharpParseOptions(LanguageVersion.Preview);
        var syntaxTrees = directory.EnumerateFiles("*.cs")
            .OrderBy(file => file.Name, StringComparer.Ordinal)
            .Select(file => CSharpSyntaxTree.ParseText(File.ReadAllText(file.FullName), options, file.FullName));

        return new ClangSharpOutput(platformTarget, syntaxTrees, staticMethodClassName);
    }

    /// <summary>
    /// Gets the target that ClangSharp generated the files for.
    /// </summary>
    public PlatformTarget PlatformTarget { get; }

    /// <summary>
    /// Gets the paths of the parsed files, in order.
    /// </summary>
    public IReadOnlyList<string> Files { get; }

    /// <summary>
    /// Gets the class with the static P/Invoke methods (<c>Ma</c>), or <see langword="null"/> if the output has none.
    /// </summary>
    public ClassDeclarationSyntax? StaticMethodClass { get; private set; }

    /// <summary>
    /// Gets the methods of the method class: the DllImports and the translated inline functions.
    /// </summary>
    public IReadOnlyDictionary<CName, MethodDeclarationSyntax> Methods => _methods;

    /// <summary>
    /// Gets the methods and constants of the method class.
    /// </summary>
    public IReadOnlyDictionary<CName, MemberDeclarationSyntax> Members => _members;

    /// <summary>
    /// Gets all structs and enums, nested ones included.
    /// </summary>
    public IReadOnlyDictionary<CName, TypeDecl> Types => _types;

    /// <summary>
    /// Gets the structs or enums that are not nested in another type.
    /// </summary>
    /// <param name="kind">The kind of the types.</param>
    /// <returns>The top-level types of <paramref name="kind"/>.</returns>
    public IEnumerable<TypeDecl> GetTopLevelTypes(TypeDeclKind kind) =>
        _types.Values.Where(typeDecl => !typeDecl.IsNested && typeDecl.Kind == kind);

    /// <summary>
    /// Gets a type of a run with renames by its C# name.
    /// </summary>
    /// <param name="name">The C# name of the type.</param>
    /// <returns>The type, or <see langword="null"/> if the output does not declare it.</returns>
    public TypeDecl? GetTypeDeclOrDefault(CSharpName name) => _types.GetValueOrDefault(new CName(name.Value));

    /// <summary>
    /// Gets the user-defined type of a field.
    /// </summary>
    /// <param name="typeSyntax">The type of the field.</param>
    /// <param name="owner">The type that declares the field; its nested types take precedence.</param>
    /// <returns>
    /// The user-defined type, or <see langword="null"/> for pointers, function pointers, predefined types,
    /// <c>nint</c> and <c>nuint</c>. A name without a declaration is a remapped typedef such as <c>ma_mutex</c>.
    /// </returns>
    public UserDefinedType? GetUserDefinedType(TypeSyntax typeSyntax, TypeDecl owner)
    {
        if (typeSyntax is not NameSyntax || typeSyntax.ToString() is "nint" or "nuint")
        {
            return null;
        }

        var typeDecl = GetTypeDeclOrDefault(typeSyntax, owner);

        return new UserDefinedType(typeDecl?.Name ?? new CName(typeSyntax.ToString()), typeDecl);
    }

    /// <summary>
    /// Gets the structs that a struct contains by value, remapped typedefs included.
    /// </summary>
    /// <param name="typeDecl">The struct.</param>
    /// <returns>The names of the embedded structs. Pointers, predefined types and enums are left out.</returns>
    /// <exception cref="ArgumentException"><paramref name="typeDecl"/> is not a struct.</exception>
    public IEnumerable<CName> GetEmbeddedStructs(TypeDecl typeDecl)
    {
        if (typeDecl.Syntax is not StructDeclarationSyntax structSyntax)
        {
            throw new ArgumentException($"Type '{typeDecl.Name}' is not a struct.", nameof(typeDecl));
        }

        foreach (var field in structSyntax.EnumerateInstanceFields())
        {
            if (GetUserDefinedType(field.Declaration.Type, typeDecl) is { IsEnum: false } userDefinedType)
            {
                yield return userDefinedType.Name;
            }
        }
    }

    #region Implementation
    private readonly Dictionary<CName, MethodDeclarationSyntax> _methods = [];
    private readonly Dictionary<CName, MemberDeclarationSyntax> _members = [];
    private readonly Dictionary<CName, TypeDecl> _types = [];

    /// <summary>
    /// Gets the declaration that <paramref name="typeSyntax"/> refers to inside <paramref name="outerTypeDecl"/>.
    /// Nested types take precedence over top-level types of the same name.
    /// </summary>
    private TypeDecl? GetTypeDeclOrDefault(TypeSyntax typeSyntax, TypeDecl outerTypeDecl)
    {
        var targetTypeName = typeSyntax.ToString();

        for (var scope = outerTypeDecl.Name.Value; scope is not null; scope = GetOuterTypeName(scope))
        {
            if (_types.TryGetValue(new CName(scope + "." + targetTypeName), out var typeDecl))
            {
                return typeDecl;
            }
        }

        return _types.GetValueOrDefault(new CName(targetTypeName));

        static string? GetOuterTypeName(string name) => name.LastIndexOf('.') switch
        {
            int index when index >= 0 => name[..index],
            _ => null,
        };
    }

    private void AddMethodClassMembers(ClassDeclarationSyntax classSyntax)
    {
        foreach (var member in classSyntax.Members)
        {
            switch (member)
            {
                case MethodDeclarationSyntax method:
                    var methodName = new CName(method.Identifier.ValueText);

                    _methods[methodName] = method;
                    _members[methodName] = method;
                    break;

                case FieldDeclarationSyntax field:
                    _members[new CName(field.Declaration.Variables[0].Identifier.ValueText)] = field;
                    break;
            }
        }
    }

    /// <summary>
    /// Adds a type and, for a struct, its nested types. A nested type is named <c>outer.inner</c>.
    /// </summary>
    private void AddType(BaseTypeDeclarationSyntax typeSyntax, CName? outerTypeName)
    {
        var typeName = new CName(
            outerTypeName is { } outer
                ? outer.Value + "." + typeSyntax.Identifier.ValueText
                : typeSyntax.Identifier.ValueText);

        switch (typeSyntax)
        {
            case StructDeclarationSyntax structSyntax:
                _types[typeName] = new TypeDecl(typeName, TypeDeclKind.Struct, structSyntax);

                foreach (var nestedType in structSyntax.Members.OfType<BaseTypeDeclarationSyntax>())
                {
                    AddType(nestedType, typeName);
                }

                break;

            case EnumDeclarationSyntax enumSyntax:
                _types[typeName] = new TypeDecl(typeName, TypeDeclKind.Enum, enumSyntax);
                break;
        }
    }
    #endregion
}
