// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.IO;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Provides what every generated C# file shares and creates the writers for the generated files.
/// </summary>
internal interface IGeneratedFileContext
{
    /// <summary>
    /// Gets the comment header of every generated C# file, without a trailing line break. It contains the
    /// auto-generated marker (<c>// &lt;auto-generated</c>).
    /// </summary>
    string Header { get; }

    /// <summary>
    /// Gets the C# namespace of the generated types.
    /// </summary>
    Namespace Namespace { get; }

    /// <summary>
    /// Gets a value indicating whether the leading comment of a file contains the auto-generated marker of
    /// <see cref="Header"/>.
    /// </summary>
    /// <param name="file">The file to check.</param>
    /// <returns><see langword="true"/> if the generator wrote the file; otherwise, <see langword="false"/>.</returns>
    bool IsGenerated(FileInfo file);

    /// <summary>
    /// Creates or overwrites a file and lets a generator write its content. The file is UTF-8 without BOM and has LF
    /// line endings, so it is the same on every OS.
    /// </summary>
    /// <param name="file">The file; its folder is created if necessary.</param>
    /// <param name="generator">Writes the content.</param>
    void Generate(FileInfo file, IFileGenerator generator);
}
