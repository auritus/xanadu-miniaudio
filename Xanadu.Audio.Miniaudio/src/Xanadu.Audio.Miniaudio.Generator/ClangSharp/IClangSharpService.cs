// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.ClangSharp;

/// <summary>
/// Runs ClangSharp on miniaudio.h and parses the generated C# files.
/// </summary>
internal interface IClangSharpService
{
    /// <summary>
    /// Runs ClangSharp for one target into a folder of its own and parses the result.
    /// </summary>
    /// <param name="name">
    /// The name of the run, e.g. <c>catalog-x86_64-pc-windows-msvc</c>. It names the output folder and the log file
    /// below the ClangSharp output folder.
    /// </param>
    /// <param name="platformTarget">The target whose declarations ClangSharp generates.</param>
    /// <param name="arguments">The options of this run in addition to miniaudio.rsp, e.g. renames.</param>
    /// <param name="cancellationToken">Stops the ClangSharp process.</param>
    /// <returns>The parsed output of the run.</returns>
    /// <exception cref="GeneratorException">ClangSharp reported an error.</exception>
    Task<ClangSharpOutput> GenerateAsync(
        string name,
        PlatformTarget platformTarget,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken = default);
}
