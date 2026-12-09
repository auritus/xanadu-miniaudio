// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Threading;
using System.Threading.Tasks;

namespace Xanadu.Audio.Miniaudio.Generator.Commands;

/// <summary>
/// Runs one command of the generator.
/// </summary>
internal interface ICommandHandler
{
    /// <summary>
    /// Runs the command.
    /// </summary>
    /// <param name="cancellationToken">Stops the command and the process it is waiting for.</param>
    /// <returns>A task that completes when the command has written its files.</returns>
    /// <exception cref="GeneratorException">The command failed; the message is meant for the user.</exception>
    Task RunAsync(CancellationToken cancellationToken);
}
