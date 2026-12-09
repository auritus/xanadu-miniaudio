// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xanadu.Audio.Miniaudio.Generator.ClangSharp;
using Xanadu.Audio.Miniaudio.Generator.Extensions;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.LayoutCatalog;

/// <summary>
/// Decides which fields of a struct the catalog lists. The command "catalog" and the test data of the command
/// "bindings" use the same rules.
/// </summary>
internal static class CatalogFields
{
    /// <summary>
    /// Gets the fields that the catalog lists for an opaque struct: those whose type is the same on every platform,
    /// and embedded opaque structs. Members of anonymous unions (backend state) and fixed buffers are left out.
    /// </summary>
    /// <param name="typeDecl">The opaque struct.</param>
    /// <param name="output">The output that declares the struct.</param>
    /// <param name="layout">The result of the layout comparison.</param>
    /// <returns>The C names of the fields.</returns>
    public static IEnumerable<CName> OpaqueFields(TypeDecl typeDecl, ClangSharpOutput output, Layout layout)
    {
        foreach (var field in ((StructDeclarationSyntax)typeDecl.Syntax).EnumerateInstanceFields())
        {
            if (field.Modifiers.Any(SyntaxKind.FixedKeyword) || IsAnonymous(field))
            {
                continue;
            }

            if (IsPlatformSpecificType(field.Declaration.Type, typeDecl, output, layout))
            {
                continue;
            }

            foreach (var variable in field.Declaration.Variables)
            {
                yield return new CName(variable.Identifier.ValueText);
            }
        }
    }

    /// <summary>
    /// Enumerates the fields that the catalog lists for a portable struct: all except anonymous unions and bitfield
    /// storage.
    /// </summary>
    /// <param name="structSyntax">The portable struct.</param>
    /// <returns>Each field with one of its variables; a field that declares several variables occurs once per variable.</returns>
    public static IEnumerable<(FieldDeclarationSyntax Field, VariableDeclaratorSyntax Variable)> EnumeratePortableFields(StructDeclarationSyntax structSyntax) =>
        structSyntax
            .EnumerateInstanceFields()
            .Where(field => !IsAnonymous(field))
            .SelectMany(field => field.Declaration.Variables.Select(variable => (field, variable)))
            .Where(fieldVariable => !fieldVariable.variable.Identifier.ValueText.StartsWith("_bitfield", StringComparison.Ordinal));

    #region Implementation
    /// <summary>
    /// Gets a value indicating whether ClangSharp generated the field for an anonymous struct or union.
    /// </summary>
    private static bool IsAnonymous(FieldDeclarationSyntax field) =>
        field.Declaration.Variables[0].Identifier.ValueText.StartsWith("Anonymous", StringComparison.Ordinal) &&
        field.AttributeLists.GetNativeTypeName()?.StartsWith("__AnonymousRecord", StringComparison.Ordinal) == true;

    /// <summary>
    /// Gets a value indicating whether the type differs between platforms. Embedded opaque structs do not count,
    /// because the bindings expose them as pointers.
    /// </summary>
    private static bool IsPlatformSpecificType(TypeSyntax typeSyntax, TypeDecl declaringType, ClangSharpOutput output, Layout layout) =>
        output.GetUserDefinedType(typeSyntax, declaringType) is { } userDefinedType
        && !layout.Opaque.Contains(userDefinedType.Name)
        && layout.PlatformSpecific.Contains(userDefinedType.Name);
    #endregion
}
