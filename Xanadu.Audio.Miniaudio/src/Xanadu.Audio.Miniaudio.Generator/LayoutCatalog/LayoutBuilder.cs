// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.ClangSharp;
using Xanadu.Audio.Miniaudio.Generator.Extensions;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.LayoutCatalog;

/// <summary>
/// Compares the ClangSharp output of all targets and decides which structs cannot have one C# layout.
/// </summary>
/// <remarks>
/// A struct is platform-specific when
/// <list type="bullet">
/// <item>its layout signature differs between targets,</item>
/// <item>it is missing on some target, or</item>
/// <item>it contains a platform-specific struct by value, also indirectly.</item>
/// </list>
/// The predefined opaque types (miniaudio's threading types) are platform-specific by definition.
/// </remarks>
internal sealed class LayoutBuilder
{
    /// <summary>
    /// Sets the outputs to compare.
    /// </summary>
    /// <param name="outputs">The output of every target, the primary target first.</param>
    /// <returns>This builder.</returns>
    public LayoutBuilder WithClangSharpOutputs(IReadOnlyList<ClangSharpOutput> outputs)
    {
        _outputs = outputs;
        return this;
    }

    /// <summary>
    /// Sets the types that are opaque regardless of the comparison.
    /// </summary>
    /// <param name="opaqueTypes">The C names of the types.</param>
    /// <returns>This builder.</returns>
    public LayoutBuilder WithPredefinedOpaqueTypes(IReadOnlyList<CName> opaqueTypes)
    {
        _predefinedOpaqueTypes = opaqueTypes;
        return this;
    }

    /// <summary>
    /// Compares the outputs and classifies the platform-specific structs.
    /// </summary>
    /// <returns>The opaque, unavailable and platform-specific types.</returns>
    /// <exception cref="LayoutException">
    /// Enum values or members of the method class differ between targets.
    /// </exception>
    public Layout Create()
    {
        var errors = new List<string>();
        var platformSpecific = new HashSet<CName>(_predefinedOpaqueTypes);
        var missing = CollectPlatformSpecificTypes(platformSpecific, errors);

        CollectEmbeddingStructs(platformSpecific);
        CompareMethodClass(errors);

        if (errors.Count > 0)
        {
            throw new LayoutException(errors);
        }

        var opaque = new SortedSet<CName>();
        var unavailable = new SortedSet<CName>();

        // Native code can measure a struct only if every target declares it; the predefined types are always opaque.
        foreach (var name in platformSpecific.Where(name => !name.IsNested))
        {
            var isOpaque = !missing.Contains(name) || _predefinedOpaqueTypes.Contains(name);

            (isOpaque ? opaque : unavailable).Add(name);
        }

        return new Layout(opaque, unavailable, platformSpecific);
    }

    #region Implementation
    private IReadOnlyList<ClangSharpOutput> _outputs = [];
    private IReadOnlyList<CName> _predefinedOpaqueTypes = [];

    /// <summary>
    /// Adds the types whose signatures differ between the targets or that are missing on some target.
    /// </summary>
    /// <returns>The names of the types that are missing on some target.</returns>
    private HashSet<CName> CollectPlatformSpecificTypes(HashSet<CName> platformSpecific, List<string> errors)
    {
        var missingTypeNames = new HashSet<CName>();

        foreach (var typeName in _outputs.SelectMany(output => output.Types.Keys).Distinct())
        {
            var signatures = _outputs
                .Select(output => output.Types.TryGetValue(typeName, out var typeDecl) ? DetermineSignature(output, typeDecl) : null)
                .ToArray();
            var isMissing = signatures.Contains(null);
            var differs = !isMissing && signatures.Distinct().Count() > 1;

            if (isMissing)
            {
                missingTypeNames.Add(typeName);
            }
            else if (!differs)
            {
                continue;
            }

            if (IsEnum(typeName))
            {
                // Enums cannot be opaque. An enum that exists only on some targets is harmless: it is just constants.
                if (differs)
                {
                    errors.Add($"Enum {typeName.Value} has different values: {Describe(signatures)}.");
                }

                continue;
            }

            platformSpecific.Add(typeName);
        }

        return missingTypeNames;
    }

    /// <summary>
    /// Adds the structs that contain a platform-specific struct by value, also indirectly.
    /// </summary>
    private void CollectEmbeddingStructs(HashSet<CName> platformSpecific)
    {
        // What each struct contains on any target.
        var embeddedStructs = new Dictionary<CName, HashSet<CName>>();

        foreach (var output in _outputs)
        {
            foreach (var typeDecl in output.Types.Values.Where(typeDecl => typeDecl.Kind == TypeDeclKind.Struct))
            {
                if (!embeddedStructs.TryGetValue(typeDecl.Name, out var structs))
                {
                    structs = [];
                    embeddedStructs[typeDecl.Name] = structs;
                }

                structs.UnionWith(output.GetEmbeddedStructs(typeDecl));
            }
        }

        // Repeat until nothing changes: ma_resource_manager contains ma_job_queue, which contains ma_mutex.
        bool changed;

        do
        {
            changed = false;

            foreach (var (name, structs) in embeddedStructs)
            {
                if (!platformSpecific.Contains(name) && structs.Overlaps(platformSpecific))
                {
                    platformSpecific.Add(name);
                    changed = true;
                }
            }
        }
        while (changed);
    }

    /// <summary>
    /// Reports the members of the method class that differ between the targets. One binding serves all targets, so
    /// every function signature and constant must be the same everywhere.
    /// </summary>
    private void CompareMethodClass(List<string> errors)
    {
        foreach (var name in _outputs.SelectMany(output => output.Members.Keys).Distinct())
        {
            var declarationCount = _outputs
                .Select(output => output.Members.GetValueOrDefault(name)?.NormalizeWhitespace().ToFullString())
                .Distinct()
                .Count();

            if (declarationCount > 1)
            {
                var platforms = _outputs
                    .Where(output => output.Members.ContainsKey(name))
                    .Select(output => output.PlatformTarget.GetPlatformString());

                errors.Add($"{name.Value} differs between targets: {string.Join(", ", platforms)}.");
            }
        }
    }

    private bool IsEnum(CName name) =>
        _outputs.Any(output => output.Types.GetValueOrDefault(name)?.Kind == TypeDeclKind.Enum);

    /// <summary>
    /// Lists the signature of each target, for an error message.
    /// </summary>
    private string Describe(string?[] signatures) =>
        string.Join(", ", _outputs.Select((output, i) => $"{output.PlatformTarget.GetPlatformString()}: {signatures[i] ?? "missing"}"));

    /// <summary>
    /// Determines everything that decides the native layout of a type on one target; equal signatures mean equal
    /// layouts. A struct's signature lists its layout attributes and, per field, the size specifier and the name. An
    /// enum's signature lists the names and values of its members.
    /// </summary>
    private static string DetermineSignature(ClangSharpOutput output, TypeDecl typeDecl)
    {
        if (typeDecl.Syntax is EnumDeclarationSyntax enumSyntax)
        {
            // Only the values matter; the underlying type (int on MSVC, uint elsewhere) has 4 bytes either way.
            return "enum" + string.Concat(enumSyntax.Members.Select(m => $" {m.Identifier.ValueText}={m.EqualsValue?.Value}"));
        }

        var structSyntax = (StructDeclarationSyntax)typeDecl.Syntax;
        var signature = new StringBuilder(LayoutAttributes(structSyntax.AttributeLists));

        foreach (var field in structSyntax.EnumerateInstanceFields())
        {
            var attributes = LayoutAttributes(field.AttributeLists);
            var fieldType = SizeSpecifier(output, field.Declaration.Type, typeDecl);
            var fixedKeyword = field.Modifiers.Any(SyntaxKind.FixedKeyword) ? "fixed " : string.Empty;

            foreach (var variable in field.Declaration.Variables)
            {
                signature.Append(
                    CultureInfo.InvariantCulture,
                    $"{attributes} {fixedKeyword}{fieldType} {variable.Identifier.ValueText}{variable.ArgumentList};");
            }
        }

        return signature.ToString();
    }

    /// <summary>
    /// Gets the part of a field type that decides the layout. Pointers are "ptr" (all targets are 64-bit), integers
    /// are their size (signedness does not matter), enums are "enum" (4 bytes), and structs are compared by name.
    /// </summary>
    private static string SizeSpecifier(ClangSharpOutput output, TypeSyntax typeSyntax, TypeDecl declaringType) => typeSyntax switch
    {
        PointerTypeSyntax => "ptr",
        FunctionPointerTypeSyntax => "ptr",
        IdentifierNameSyntax { Identifier.ValueText: "nint" or "nuint" } => "ptr",
        PredefinedTypeSyntax predefined => SizeOf(predefined),
        // Remapped typedefs such as ma_mutex count as structs, too.
        _ when output.GetUserDefinedType(typeSyntax, declaringType) is { } userDefinedType =>
            userDefinedType.IsEnum ? "enum" : "struct:" + userDefinedType.Name.Value,
        _ => typeSyntax.ToString(),
    };

    private static string SizeOf(PredefinedTypeSyntax type) => type.Keyword.ValueText switch
    {
        "sbyte" or "byte" or "bool" => "1",
        "short" or "ushort" or "char" => "2",
        "int" or "uint" or "float" => "4",
        "long" or "ulong" or "double" => "8",
        { } other => other,
    };

    /// <summary>
    /// Gets the attributes that change the layout: <c>[StructLayout]</c>, <c>[FieldOffset]</c> and <c>[InlineArray]</c>.
    /// </summary>
    private static string LayoutAttributes(SyntaxList<AttributeListSyntax> attributeLists) =>
        string.Concat(attributeLists
            .SelectMany(attributeList => attributeList.Attributes)
            .Where(attribute => attribute.Name.ToString() is "StructLayout" or "FieldOffset" or "InlineArray")
            .Select(attribute => $"[{attribute.NormalizeWhitespace()}]"));
    #endregion
}
