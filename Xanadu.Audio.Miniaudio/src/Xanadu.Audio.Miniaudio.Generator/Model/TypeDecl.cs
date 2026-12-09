// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Xanadu.Audio.Miniaudio.Generator.Model;

/// <summary>
/// Represents a struct or enum in the output of ClangSharp.
/// </summary>
/// <param name="Name">The name in the output; a nested type is named <c>outer.inner</c>.</param>
/// <param name="Kind">Whether the type is a struct or an enum.</param>
/// <param name="Syntax">The declaration.</param>
internal sealed record TypeDecl(
    CName Name,
    TypeDeclKind Kind,
    BaseTypeDeclarationSyntax Syntax)
{
    /// <summary>
    /// Gets the path of the file that declares the type.
    /// </summary>
    public string File => Syntax.SyntaxTree.FilePath;

    /// <summary>
    /// Gets a value indicating whether the type is declared inside another type.
    /// </summary>
    public bool IsNested => Name.IsNested;
}
