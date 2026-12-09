// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

namespace Xanadu.Audio.Miniaudio.Generator.Services;

/// <summary>
/// Represents where and with which arguments a process runs.
/// </summary>
/// <param name="WorkingDirectory">The working directory of the process.</param>
/// <param name="Arguments">The command-line arguments, unquoted.</param>
internal sealed record ProcessLaunchContext(
    string WorkingDirectory,
    string[] Arguments);
