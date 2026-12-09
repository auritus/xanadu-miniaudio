// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Xanadu.Audio.Miniaudio.Generator.Extensions;

/// <summary>
/// Provides extension methods for the structs that ClangSharp generates.
/// </summary>
internal static class TypeDeclarationSyntaxExtensions
{
    extension(TypeDeclarationSyntax typeSyntax)
    {
        /// <summary>
        /// Enumerates the fields that are part of the layout: all fields except static and constant ones.
        /// </summary>
        /// <returns>The instance fields, in declaration order.</returns>
        public IEnumerable<FieldDeclarationSyntax> EnumerateInstanceFields() =>
            typeSyntax.Members
                .OfType<FieldDeclarationSyntax>()
                .Where(field => !field.Modifiers.Any(SyntaxKind.StaticKeyword) && !field.Modifiers.Any(SyntaxKind.ConstKeyword));
    }
}
