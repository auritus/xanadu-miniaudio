// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Xanadu.Audio.Miniaudio.Generator.Extensions;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Services;

namespace Xanadu.Audio.Miniaudio.Generator.ClangSharp;

/// <summary>
/// Runs ClangSharpPInvokeGenerator as a local .NET tool.
/// </summary>
/// <remarks>
/// Each run writes to the folder <c>&lt;name&gt;</c> below <see cref="Context.ClangSharpOutputDir"/> and keeps its
/// log in <c>&lt;name&gt;.log</c>. The options of the run go to the temporary response file <c>&lt;name&gt;.rsp</c>,
/// because the renames exceed the length limit of a command line.
/// </remarks>
/// <param name="context">The settings and paths of the generator.</param>
/// <param name="dotNetTools">Runs the local .NET tools.</param>
internal sealed partial class ClangSharpService(
    Context context,
    IDotNetTools dotNetTools) : IClangSharpService
{
    /// <inheritdoc/>
    public async Task<ClangSharpOutput> GenerateAsync(
        string name,
        PlatformTarget platformTarget,
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken = default)
    {
        var outputDir = new DirectoryInfo(Path.Combine(context.ClangSharpOutputDir.FullName, name));
        var logFile = new FileInfo(outputDir.FullName + ".log");
        var responseFile = new FileInfo(outputDir.FullName + ".rsp");

        if (outputDir.Exists)
        {
            outputDir.Delete(recursive: true);
        }

        outputDir.Create();

        await File.WriteAllLinesAsync(responseFile.FullName, arguments, cancellationToken);

        using var logger = new StringWriter();

        try
        {
            await dotNetTools.RunAsync(
                new ClangSharpInvocation(
                    platformTarget,
                    [context.ResponseFile, responseFile],
                    outputDir,
                    context.ClangSharpNamespace,
                    context.HeaderTemplateFile),
                logger,
                cancellationToken);
        }
        finally
        {
            responseFile.Delete();
        }

        var log = logger.ToString();

        await File.WriteAllTextAsync(logFile.FullName, log, cancellationToken);

        if (Error().IsMatch(log))
        {
            throw new GeneratorException($"ClangSharp failed for {platformTarget.GetPlatformString()}, see {logFile.FullName}.");
        }

        return ClangSharpOutput.Load(platformTarget, outputDir, context.StaticMethodClassName);
    }

    #region Implementation
    /// <summary>
    /// Matches the lines of a log that report an error or a skipped declaration.
    /// </summary>
    [GeneratedRegex(@"^\s*Error|fatal error|^Skipping", RegexOptions.Multiline | RegexOptions.IgnoreCase)]
    private static partial Regex Error();
    #endregion
}
