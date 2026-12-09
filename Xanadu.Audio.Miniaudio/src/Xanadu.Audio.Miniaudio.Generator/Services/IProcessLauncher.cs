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
/// Starts processes and waits for them to exit.
/// </summary>
internal interface IProcessLauncher
{
    /// <summary>
    /// Runs a process to its end.
    /// </summary>
    /// <param name="fileName">The program to start, e.g. <c>dotnet</c>.</param>
    /// <param name="context">The working directory and the arguments.</param>
    /// <param name="logger">Receives standard output and standard error; <see langword="null"/> discards them.</param>
    /// <param name="cancellationToken">Kills the process and its children.</param>
    /// <returns>The exit code of the process.</returns>
    Task<int> RunAsync(
        string fileName,
        ProcessLaunchContext context,
        TextWriter? logger = null,
        CancellationToken cancellationToken = default);
}
