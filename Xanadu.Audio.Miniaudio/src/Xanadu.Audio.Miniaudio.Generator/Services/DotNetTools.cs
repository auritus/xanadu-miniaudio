// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Xanadu.Audio.Miniaudio.Generator.Services;

/// <summary>
/// Runs the local .NET tools with <c>dotnet</c>.
/// </summary>
/// <param name="workingDirectory">The repository root, where .config/dotnet-tools.json lists the tools.</param>
/// <param name="processLauncher">Starts the <c>dotnet</c> processes.</param>
internal sealed class DotNetTools(
    DirectoryInfo workingDirectory,
    IProcessLauncher processLauncher) : IDotNetTools
{
    /// <inheritdoc/>
    public Task RestoreAsync(CancellationToken cancellationToken) =>
        _restore ??= RestoreCoreAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<int> RunAsync(
        IDotNetToolInvocation args,
        TextWriter? logger = null,
        CancellationToken cancellationToken = default) =>
        processLauncher.RunAsync("dotnet", CreateLaunchContext([args.ToolName, .. args.Arguments]), logger, cancellationToken);

    #region Implementation
    private Task? _restore;

    private async Task RestoreCoreAsync(CancellationToken cancellationToken)
    {
        using var logger = new StringWriter();

        var exitCode = await processLauncher.RunAsync("dotnet", CreateLaunchContext(["tool", "restore"]), logger, cancellationToken);

        if (exitCode != 0)
        {
            throw new GeneratorException($"Failed to restore the .NET tools (exit code {exitCode}).{Environment.NewLine}{logger}");
        }
    }

    private ProcessLaunchContext CreateLaunchContext(string[] arguments) =>
        new(workingDirectory.FullName, arguments);
    #endregion
}
