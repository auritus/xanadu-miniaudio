// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.IO;

namespace Xanadu.Audio.Miniaudio.Generator;

/// <summary>
/// Represents the repository that the generator works in.
/// </summary>
internal interface ICodeRepository
{
    /// <summary>
    /// Gets the root folder of the repository.
    /// </summary>
    DirectoryInfo Directory { get; }

    /// <summary>
    /// Gets the C header that the bindings are generated from.
    /// </summary>
    FileInfo HeaderFile { get; }

    /// <summary>
    /// Reads the version of the C library from its header.
    /// </summary>
    /// <returns>The version with three parts: major, minor and revision.</returns>
    /// <exception cref="GeneratorException">The header does not define the version.</exception>
    Version GetVersion();
}
