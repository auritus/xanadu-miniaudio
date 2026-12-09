// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Xanadu.Audio.Miniaudio.Generator.Extensions;

/// <summary>
/// Provides extension methods for the P/Invoke methods that ClangSharp generates.
/// </summary>
internal static class MethodDeclarationSyntaxExtensions
{
    extension(MethodDeclarationSyntax method)
    {
        /// <summary>
        /// Gets the C name of the native function.
        /// </summary>
        /// <returns>
        /// The <c>EntryPoint</c> of the DllImport if ClangSharp renamed the method; otherwise, the method name.
        /// </returns>
        public string GetExportName() =>
            method.AttributeLists
                .SelectMany(attributeList => attributeList.Attributes)
                .Where(attribute => attribute.Name.ToString() == "DllImport")
                .SelectMany(attribute => attribute.ArgumentList?.Arguments ?? [])
                .Where(argument => argument.NameEquals?.Name.Identifier.ValueText == "EntryPoint")
                .Select(argument => ((LiteralExpressionSyntax)argument.Expression).Token.ValueText)
                .FirstOrDefault() ?? method.Identifier.ValueText;
    }
}
