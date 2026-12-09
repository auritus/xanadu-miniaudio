// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.IO;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Generates the content of one file. Everything the file needs is passed to the constructor of the implementation;
/// <see cref="IGeneratedFileContext.Generate"/> creates the file.
/// </summary>
internal interface IFileGenerator
{
    /// <summary>
    /// Writes the content of the file.
    /// </summary>
    /// <param name="writer">Receives the content.</param>
    /// <param name="context">The header and namespace of the generated files.</param>
    void Write(TextWriter writer, IGeneratedFileContext context);
}
