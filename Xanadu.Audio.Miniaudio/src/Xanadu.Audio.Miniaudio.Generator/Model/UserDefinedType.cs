// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

namespace Xanadu.Audio.Miniaudio.Generator.Model;

/// <summary>
/// Represents the type of a field when C defines it, not the language: a struct or enum of the output
/// (<see cref="Decl"/>), or a remapped typedef such as <c>ma_mutex</c>, which has no declaration. Only such types can
/// be platform-specific, opaque or nested; pointers and built-in types (<c>int</c>, <c>nint</c>, ...) cannot.
/// </summary>
/// <param name="Name">The name of the type in the output.</param>
/// <param name="Decl">The declaration, or <see langword="null"/> for a remapped typedef.</param>
internal readonly record struct UserDefinedType(
    CName Name,
    TypeDecl? Decl)
{
    /// <summary>
    /// Gets a value indicating whether the type is an enum.
    /// </summary>
    public bool IsEnum => Decl?.Kind == TypeDeclKind.Enum;
}
