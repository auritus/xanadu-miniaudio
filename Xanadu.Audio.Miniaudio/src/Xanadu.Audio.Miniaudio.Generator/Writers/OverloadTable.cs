// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;
using System.IO;

namespace Xanadu.Audio.Miniaudio.Generator.Writers;

/// <summary>
/// Represents the hand-maintained table overloads.txt: per C function, the parameters that its overload changes.
/// </summary>
/// <remarks>
/// Each line names a function and its changes, e.g. <c>ma_sound_init_from_file pFilePath=string flags=MaSoundFlags</c>.
/// Empty lines and lines that start with # are ignored.
/// </remarks>
internal sealed class OverloadTable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="OverloadTable"/> class.
    /// </summary>
    /// <param name="source">The origin of the table for error messages, e.g. the path of overloads.txt.</param>
    /// <param name="functions">The change of each parameter (parameter name to change), by C function.</param>
    public OverloadTable(string source, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> functions)
    {
        Source = source;
        Functions = functions;
    }

    /// <summary>
    /// Gets the origin of the table for error messages, e.g. the path of overloads.txt.
    /// </summary>
    public string Source { get; }

    /// <summary>
    /// Gets the change of each parameter (parameter name to change), by C function.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Functions { get; }

    /// <summary>
    /// Reads the table from a file.
    /// </summary>
    /// <param name="file">overloads.txt.</param>
    /// <returns>The table.</returns>
    /// <exception cref="GeneratorException">A line is malformed or a function is listed twice.</exception>
    public static OverloadTable Load(FileInfo file) => Parse(File.ReadLines(file.FullName), file.FullName);

    /// <summary>
    /// Parses the lines of a table.
    /// </summary>
    /// <param name="lines">The lines.</param>
    /// <param name="source">The origin of the lines for error messages.</param>
    /// <returns>The table.</returns>
    /// <exception cref="GeneratorException">A line is malformed or a function is listed twice.</exception>
    public static OverloadTable Parse(IEnumerable<string> lines, string source)
    {
        var functions = new Dictionary<string, IReadOnlyDictionary<string, string>>(StringComparer.Ordinal);
        var lineNumber = 0;

        foreach (var line in lines)
        {
            lineNumber++;

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            if (parts.Length == 0 || parts[0].StartsWith('#'))
            {
                continue;
            }

            var changes = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var part in parts[1..])
            {
                var nameAndChange = part.Split('=', 2);

                if (nameAndChange.Length != 2 || nameAndChange[0].Length == 0 || nameAndChange[1].Length == 0
                    || !changes.TryAdd(nameAndChange[0], nameAndChange[1]))
                {
                    throw new GeneratorException($"{source}({lineNumber}): '{part}' is not <parameter>=<change>, or the parameter is listed twice.");
                }
            }

            if (!functions.TryAdd(parts[0], changes))
            {
                throw new GeneratorException($"{source}({lineNumber}): function {parts[0]} is listed twice.");
            }
        }

        return new OverloadTable(source, functions);
    }
}
