// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Collections.Generic;

namespace Xanadu.Audio.Miniaudio.Generator.Services;

/// <summary>
/// Describes a call of a local .NET tool.
/// </summary>
internal interface IDotNetToolInvocation
{
    /// <summary>
    /// Gets the command name of the tool, as listed in .config/dotnet-tools.json.
    /// </summary>
    string ToolName { get; }

    /// <summary>
    /// Gets the command-line arguments of the tool.
    /// </summary>
    IEnumerable<string> Arguments { get; }
}
