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
    /// <returns>The C# name, or <paramref name="name"/> unchanged if it has no rename (fields, constants).</returns>
    CSharpName GetCSharpName(CName name);
}
