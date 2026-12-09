// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;
using System.IO;
using Xanadu.Audio.Miniaudio.Generator.Extensions;
using Xanadu.Audio.Miniaudio.Generator.Model;
using Xanadu.Audio.Miniaudio.Generator.Services;

namespace Xanadu.Audio.Miniaudio.Generator.ClangSharp;

/// <summary>
/// Represents one call of the local .NET tool ClangSharpPInvokeGenerator.
/// </summary>
/// <param name="PlatformTarget">The target whose declarations ClangSharp generates.</param>
/// <param name="ResponseFiles">The response files with the options, in order.</param>
/// <param name="Output">The folder for the generated C# files.</param>
/// <param name="Namespace">The C# namespace of the generated types.</param>
/// <param name="HeaderFile">The comment header of every generated file; <see langword="null"/> for none.</param>
internal sealed record ClangSharpInvocation(
    PlatformTarget PlatformTarget,
    IReadOnlyList<FileInfo> ResponseFiles,
    DirectoryInfo Output,
    Namespace Namespace,
    FileInfo? HeaderFile = null) : IDotNetToolInvocation
{
    #region IDotNetToolArgs
    /// <inheritdoc/>
    public string ToolName => "ClangSharpPInvokeGenerator";

    /// <inheritdoc/>
    public IEnumerable<string> Arguments
    {
        get
        {
            foreach (var responseFile in ResponseFiles)
            {
                yield return "@" + responseFile.FullName;
            }

            yield return "--output";
            yield return Output.FullName;

            yield return "--namespace";
            yield return Namespace.Value;

            if (HeaderFile is { } headerFile)
            {
                yield return "--header-file";
                yield return headerFile.FullName;
            }

            // Only the stub headers in stubs/ (include path in miniaudio.rsp) are used, never the system headers of
            // the host, so the result is the same on every host:
            //   -ffreestanding     assumes no C library.
            //   -nostdinc drops    the system include paths.
            //   -fsigned-char      makes char signed on every target. It is unsigned on ARM Linux and Android; sbyte
            //                      everywhere keeps the method class identical.
            yield return "--additional";
            yield return $"--target={PlatformTarget.GetPlatformString()}";
            yield return "-ffreestanding";
            yield return "-nostdinc";
            yield return "-fsigned-char";
        }
    }
    #endregion
}
