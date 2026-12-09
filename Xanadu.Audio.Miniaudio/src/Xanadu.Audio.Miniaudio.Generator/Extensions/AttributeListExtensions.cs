// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Xanadu.Audio.Miniaudio.Generator.Extensions;

/// <summary>
/// Provides extension methods for the attributes that ClangSharp generates.
/// </summary>
internal static class AttributeListExtensions
{
    extension(SyntaxList<AttributeListSyntax> attributeLists)
    {
        /// <summary>
        /// Gets the C type from the attribute <c>[NativeTypeName("...")]</c>.
        /// </summary>
        /// <returns>The C type, or <see langword="null"/> if the attribute is missing.</returns>
        public string? GetNativeTypeName() =>
            attributeLists.SelectMany(attributeList => attributeList.Attributes)
                .Where(attribute =>
                    attribute.Name.ToString() == "NativeTypeName" &&
                    attribute.ArgumentList?.Arguments.Count == 1)
                .Select(attribute => attribute.ArgumentList!.Arguments[0].Expression)
                .OfType<LiteralExpressionSyntax>()
                .Select(literal => literal.Token.ValueText)
                .FirstOrDefault();
    }
}
