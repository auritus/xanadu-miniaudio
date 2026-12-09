// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Xanadu.Audio.Miniaudio.Generator.Services;

/// <summary>
/// Runs the local .NET tools of the repository.
/// </summary>
internal interface IDotNetTools
{
    /// <summary>
    /// Restores the local .NET tools. Only the first call runs <c>dotnet tool restore</c>.
    /// </summary>
    /// <param name="cancellationToken">Stops the restore.</param>
    /// <returns>A task that completes when the tools are restored.</returns>
    /// <exception cref="GeneratorException">The restore failed.</exception>
    Task RestoreAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Runs a local .NET tool in the repository root.
    /// </summary>
    /// <param name="args">The tool and its arguments.</param>
    /// <param name="logger">Receives standard output and standard error; <see langword="null"/> discards them.</param>
    /// <param name="cancellationToken">Kills the tool process.</param>
    /// <returns>The exit code of the tool.</returns>
    Task<int> RunAsync(IDotNetToolInvocation args, TextWriter? logger = null, CancellationToken cancellationToken = default);
}
