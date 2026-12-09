// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

namespace Xanadu.Audio.Miniaudio.Generator.Model;

/// <summary>
/// Specifies the kind of a <see cref="TypeDecl"/>.
/// </summary>
internal enum TypeDeclKind
{
    /// <summary>
    /// A struct; C unions are structs with explicit layout.
    /// </summary>
    Struct,

    /// <summary>
    /// An enum.
    /// </summary>
    Enum,
}
