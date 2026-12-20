// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.ClangSharp;
using Xanadu.Audio.Miniaudio.Generator.Extensions;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Services;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Writes a platform-specific struct as C# struct without fields: the members of <see cref="StructMemoryMembers"/>
/// and one property per field that the catalog lists. Size, alignment and offsets are read once from the
/// native library (<see cref="LayoutFields"/>, written by <see cref="LayoutClassWriter"/>); the JIT treats them as
/// constants afterwards.
/// </summary>
internal sealed class OpaqueStructWriter : IFileGenerator
{
    /// <summary>
    /// Initializes a new instance of the <see cref="OpaqueStructWriter"/> class and determines the
    /// <c>MaLayout</c> fields of the struct.
    /// </summary>
    /// <param name="name">The C# name of the struct.</param>
    /// <param name="opaqueType">The catalog entry of the struct: its C name and the fields that the catalog lists.</param>
    /// <param name="output">The output of the primary target, generated with C# names.</param>
    /// <param name="opaqueNames">The C# names of all opaque structs; embedded ones become pointer properties.</param>
    /// <param name="naming">Gives the C# names of the fields that the catalog lists by their C names.</param>
    public OpaqueStructWriter(
        CSharpName name,
        OpaqueType opaqueType,
        ClangSharpOutput output,
        IReadOnlySet<CSharpName> opaqueNames,
        INamingService naming)
    {
        _name = name;
        _cType = opaqueType.TypeName;
        _sizeKey = AddLayoutField("sizeof", new LayoutQuery(LayoutOperator.Sizeof, _cType));
        _alignKey = AddLayoutField("alignof", new LayoutQuery(LayoutOperator.Alignof, _cType));

        // Platform-specific typedefs such as ma_mutex have no declaration on the primary target, hence no fields.
        if (output.GetTypeDeclOrDefault(name) is not { } typeDecl)
        {
            return;
        }

        _usings.UnionWith(((CompilationUnitSyntax)typeDecl.Syntax.SyntaxTree.GetRoot()).Usings.Select(u => u.Name!.ToString()));

        // The catalog lists C names; the declaration has C# names.
        var catalogFields = opaqueType.MemberNames.ToDictionary(
            fieldName => naming.GetFieldCSharpName(_cType, fieldName).Value,
            StringComparer.Ordinal);
        var nestedToCopy = new SortedSet<string>(StringComparer.Ordinal);

        foreach (var field in ((StructDeclarationSyntax)typeDecl.Syntax).EnumerateInstanceFields())
        {
            foreach (var variable in field.Declaration.Variables)
            {
                if (catalogFields.TryGetValue(variable.Identifier.ValueText, out var cField))
                {
                    _accessors.Add(CreateAccessor(output, opaqueNames, field, variable, cField, typeDecl, nestedToCopy));
                }
            }
        }

        AddNestedDependencies(output, name.Value, nestedToCopy);

        // Copied verbatim; ClangSharp already indents nested types one level.
        _nestedTypes.AddRange(nestedToCopy.Select(nested => output.Types[new CName(nested)].Syntax.ToFullString().TrimStart('\r', '\n').TrimEnd()));
    }

    /// <summary>
    /// Gets the <c>MaLayout</c> fields that the struct reads, in order.
    /// </summary>
    public IReadOnlyList<LayoutField> LayoutFields => _layoutFields;

    /// <inheritdoc/>
    public void Write(TextWriter writer, IGeneratedFileContext context)
    {
        var name = _name.Value;
        var cType = _cType.Value;

        writer.WriteLine(context.Header);

        foreach (var u in _usings)
        {
            writer.WriteLine($"using {u};");
        }

        writer.WriteLine();
        writer.WriteLine($"namespace {context.Namespace};");
        writer.WriteLine();
        writer.WriteLine("/// <summary>");
        writer.WriteLine($"/// <c>{cType}</c>. Its layout differs between platforms, so the struct has no managed fields (opaque).");
        writer.WriteLine("/// </summary>");
        writer.WriteLine("/// <remarks>");
        writer.WriteLine("/// Use it only through pointers: allocate with <see cref=\"Alloc\"/> and release with <see cref=\"Free\"/>.");
        writer.WriteLine("/// The properties access native fields at offsets from the catalog of the native library.");
        writer.WriteLine("/// </remarks>");
        writer.WriteLine($"public unsafe partial struct {name}");
        writer.WriteLine("{");
        StructMemoryMembers.Write(writer, name, cType, $"(nuint)MaLayout.{_sizeKey}", $"(nuint)MaLayout.{_alignKey}");

        foreach (var accessor in _accessors)
        {
            WriteAccessor(writer, accessor);
        }

        foreach (var nestedType in _nestedTypes)
        {
            writer.WriteLine();
            writer.WriteLine(nestedType);
        }

        writer.WriteLine("}");
    }

    #region Implementation
    private readonly CSharpName _name;
    private readonly CName _cType;
    private readonly string _sizeKey;
    private readonly string _alignKey;
    private readonly SortedSet<string> _usings = new(
        ["System.Diagnostics.CodeAnalysis", "System.Runtime.CompilerServices", "System.Runtime.InteropServices"],
        StringComparer.Ordinal);
    private readonly List<LayoutField> _layoutFields = [];
    private readonly List<Accessor> _accessors = [];
    private readonly List<string> _nestedTypes = [];

    /// <summary>
    /// Represents the property of a field.
    /// </summary>
    /// <param name="Name">The name of the property, the C# name of the field.</param>
    /// <param name="TypeText">The C# type of the field.</param>
    /// <param name="NativeType">The C type of the field, or <see langword="null"/> if ClangSharp did not record it.</param>
    /// <param name="ByPointer">Whether the property returns a pointer to an embedded opaque struct.</param>
    /// <param name="OffsetKey">The <c>MaLayout</c> field with the offset.</param>
    private sealed record Accessor(string Name, string TypeText, string? NativeType, bool ByPointer, string OffsetKey);

    /// <summary>
    /// Creates the property of a field: a <c>ref</c> to the field at its native offset, or a pointer for an embedded
    /// opaque struct. Nested types that the field uses are added to <paramref name="nestedToCopy"/>.
    /// </summary>
    private Accessor CreateAccessor(
        ClangSharpOutput output,
        IReadOnlySet<CSharpName> opaqueNames,
        FieldDeclarationSyntax field,
        VariableDeclaratorSyntax variable,
        CName cField,
        TypeDecl owner,
        SortedSet<string> nestedToCopy)
    {
        var byPointer = false;

        // Unresolved names are remapped typedefs (MaBool8, MaMutex): opaque ones by name, the others portable.
        if (output.GetUserDefinedType(field.Declaration.Type, owner) is { } userDefinedType)
        {
            if (opaqueNames.Contains(new CSharpName(userDefinedType.Name.Value)))
            {
                // An embedded opaque struct is exposed as a pointer to it.
                byPointer = true;
            }
            else if (userDefinedType.Decl?.IsNested == true)
            {
                nestedToCopy.Add(DirectChild(owner.Name.Value, userDefinedType.Name.Value)!);
            }
        }

        return new Accessor(
            variable.Identifier.Text,
            field.Declaration.Type.ToString(),
            field.AttributeLists.GetNativeTypeName(),
            byPointer,
            AddLayoutField(cField.Value, new LayoutQuery(LayoutOperator.OffsetOf, _cType, cField)));
    }

    private static void WriteAccessor(TextWriter writer, Accessor accessor)
    {
        var (name, typeText, nativeType, byPointer, offsetKey) = accessor;
        var address = $"(byte*)Unsafe.AsPointer(ref this) + MaLayout.{offsetKey}";

        writer.WriteLine();

        if (nativeType is not null)
        {
            writer.WriteLine($"    /// <summary>Native type <c>{SecurityElement.Escape(nativeType)}</c>.</summary>");
        }

        if (byPointer)
        {
            writer.WriteLine($"    public {typeText}* {name}");
            writer.WriteLine("    {");
            writer.WriteLine("        [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            writer.WriteLine($"        get => ({typeText}*)({address});");
            writer.WriteLine("    }");
        }
        else
        {
            writer.WriteLine($"    public ref {typeText} {name}");
            writer.WriteLine("    {");
            writer.WriteLine("        [MethodImpl(MethodImplOptions.AggressiveInlining)]");
            writer.WriteLine($"        get => ref *({typeText}*)({address});");
            writer.WriteLine("    }");
        }
    }

    /// <summary>
    /// Adds the nested types that the copied nested types use: siblings inside the same outer struct.
    /// </summary>
    private static void AddNestedDependencies(ClangSharpOutput output, string outer, SortedSet<string> nestedToCopy)
    {
        var pending = new Queue<string>(nestedToCopy);

        while (pending.TryDequeue(out var nested))
        {
            var nestedDecl = output.Types[new CName(nested)];

            // Nested enums contain nothing.
            if (nestedDecl.Kind != TypeDeclKind.Struct)
            {
                continue;
            }

            foreach (var dependency in output.GetEmbeddedStructs(nestedDecl))
            {
                if (DirectChild(outer, dependency.Value) is { } child && nestedToCopy.Add(child))
                {
                    pending.Enqueue(child);
                }
            }
        }
    }

    /// <summary>
    /// Adds a field to <see cref="LayoutFields"/>.
    /// </summary>
    /// <returns>The C# name of the field, <c>type__member</c>.</returns>
    private string AddLayoutField(string member, LayoutQuery query)
    {
        var key = $"{_name.Value}__{member}";

        _layoutFields.Add(new LayoutField(key, query));

        return key;
    }

    /// <summary>
    /// Gets the direct child of <paramref name="outer"/> that contains <paramref name="nested"/>: for
    /// <c>outer.A.B</c> it is <c>outer.A</c>. Returns <see langword="null"/> if <paramref name="nested"/> is not inside
    /// <paramref name="outer"/>.
    /// </summary>
    private static string? DirectChild(string outer, string nested)
    {
        if (!nested.StartsWith(outer + ".", StringComparison.Ordinal))
        {
            return null;
        }

        var end = nested.IndexOf('.', outer.Length + 1);

        return end < 0 ? nested : nested[..end];
    }
    #endregion
}
