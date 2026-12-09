// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Xanadu.Audio.Miniaudio.Generator.Services;

/// <summary>
/// Starts processes with <see cref="Process"/> and reads their output as UTF-8.
/// </summary>
internal sealed class ProcessLauncher : IProcessLauncher
{
    #region IProcessLauncher
    /// <inheritdoc/>
    public async Task<int> RunAsync(
        string fileName,
        ProcessLaunchContext context,
        TextWriter? logger = null,
        CancellationToken cancellationToken = default)
    {
        using var process = new Process
        {
            StartInfo = CreateStartInfo(fileName, context),
        };

        if (logger is not null)
        {
            var handler = CreateDataReceivedHandler(logger);

            process.OutputDataReceived += handler;
            process.ErrorDataReceived += handler;
        }

        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        try
        {
            await process.WaitForExitAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            Kill(process);
            throw;
        }

        return process.ExitCode;
    }
    #endregion

    #region Implementation
    private static ProcessStartInfo CreateStartInfo(string fileName, ProcessLaunchContext context) =>
        new(fileName, context.Arguments)
        {
            WorkingDirectory = context.WorkingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };

    /// <summary>
    /// Creates a handler that writes each line of standard output and standard error to <paramref name="logger"/>.
    /// The two streams arrive on different threads, so the handler serializes the writes.
    /// </summary>
    private static DataReceivedEventHandler CreateDataReceivedHandler(TextWriter logger)
    {
        var @lock = new Lock();

        return (_, e) =>
        {
            if (e.Data is not { } text)
            {
                return;
            }

            lock (@lock)
            {
                logger.WriteLine(text);
            }
        };
    }

    /// <summary>
    /// Kills the process and its children, e.g. the ClangSharp process that <c>dotnet</c> started.
    /// </summary>
    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (InvalidOperationException)
        {
            // The process has exited in the meantime.
        }
    }
    #endregion
}
