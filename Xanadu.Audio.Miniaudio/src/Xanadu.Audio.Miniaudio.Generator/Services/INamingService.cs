// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.Services;

/// <summary>
/// Translates between the C names of miniaudio and the names of the C# bindings.
/// </summary>
internal interface INamingService
{
    /// <summary>
    /// Gets all renames, as passed to ClangSharp with <c>--remap</c>.
    /// </summary>
    IReadOnlyDictionary<CName, CSharpName> CNameToCSharpNameMap { get; }

    /// <summary>
    /// Gets the C name of a C# name.
    /// </summary>
    /// <param name="name">The C# name of a type or function.</param>
    /// <returns>The C name, or <paramref name="name"/> unchanged if it is not a renamed name.</returns>
    CName GetCName(CSharpName name);

    /// <summary>
    /// Gets the C# name of a C name.
    /// </summary>
    /// <param name="name">The C name.</param>
    /// <returns>The C# name, or <paramref name="name"/> unchanged if it has no rename (constants).</returns>
    CSharpName GetCSharpName(CName name);

    /// <summary>
    /// Gets the C name of a field of a top-level struct.
    /// </summary>
    /// <param name="type">The C name of the struct.</param>
    /// <param name="field">The C# name of the field.</param>
    /// <returns>The C name, or <paramref name="field"/> unchanged if it is not a renamed field.</returns>
    CName GetFieldCName(CName type, CSharpName field);

    /// <summary>
    /// Gets the C# name of a field of a top-level struct.
    /// </summary>
    /// <param name="type">The C name of the struct.</param>
    /// <param name="field">The C name of the field.</param>
    /// <returns>The C# name, or <paramref name="field"/> unchanged if it is not a renamed field.</returns>
    CSharpName GetFieldCSharpName(CName type, CName field);
}
