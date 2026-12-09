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
/// Provides extension methods for the method class that ClangSharp generates.
/// </summary>
internal static class ClassDeclarationSyntaxExtensions
{
    extension(ClassDeclarationSyntax classSyntax)
    {
        /// <summary>
        /// Gets the <c>static extern</c> methods, i.e. the DllImports.
        /// </summary>
        /// <returns>The DllImports, in declaration order.</returns>
        public IReadOnlyList<MethodDeclarationSyntax> GetExternMethods() =>
        [
            .. classSyntax.Members
                .OfType<MethodDeclarationSyntax>()
                .Where(method => method.Modifiers.Any(SyntaxKind.ExternKeyword)),
        ];
    }
}
