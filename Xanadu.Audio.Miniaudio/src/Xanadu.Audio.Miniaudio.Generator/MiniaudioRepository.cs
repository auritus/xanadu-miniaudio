// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace Xanadu.Audio.Miniaudio.Generator;

/// <summary>
/// Represents the repository of the bindings: the first folder at or above a start folder that contains
/// externals/miniaudio/miniaudio.h.
/// </summary>
internal sealed partial class MiniaudioRepository : ICodeRepository
{
    /// <summary>
    /// Initializes a new instance of the <see cref="MiniaudioRepository"/> class by searching upwards from
    /// <paramref name="directory"/>.
    /// </summary>
    /// <param name="directory">The folder to start the search in; <see langword="null"/> for the generator's output folder.</param>
    /// <exception cref="GeneratorException">No folder contains miniaudio.h, e.g. because the submodule is missing.</exception>
    public MiniaudioRepository(string? directory = null)
    {
        (Directory, HeaderFile) = FindRepository(directory ?? AppContext.BaseDirectory);
    }

    /// <inheritdoc/>
    public DirectoryInfo Directory { get; }

    /// <summary>
    /// Gets miniaudio.h in the submodule externals/miniaudio.
    /// </summary>
    public FileInfo HeaderFile { get; }

    /// <summary>
    /// Reads the miniaudio version from the defines <c>MA_VERSION_MAJOR</c>, <c>MA_VERSION_MINOR</c> and
    /// <c>MA_VERSION_REVISION</c> in miniaudio.h.
    /// </summary>
    /// <returns>The miniaudio version, e.g. 0.11.25.</returns>
    /// <exception cref="GeneratorException">miniaudio.h lacks one of the defines.</exception>
    public Version GetVersion()
    {
        var parts = VersionDefine()
            .Matches(File.ReadAllText(HeaderFile.FullName))
            .ToDictionary(
                match => match.Groups[1].Value,
                match => int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));

        int Part(string name) => parts.TryGetValue(name, out var value)
            ? value
            : throw new GeneratorException($"{HeaderFile.FullName} does not define MA_VERSION_{name}.");

        return new Version(Part("MAJOR"), Part("MINOR"), Part("REVISION"));
    }

    #region Implementation
    [GeneratedRegex(@"#define\s+MA_VERSION_(MAJOR|MINOR|REVISION)\s+(\d+)")]
    private static partial Regex VersionDefine();

    private static (DirectoryInfo Directory, FileInfo HeaderFile) FindRepository(string start)
    {
        for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
        {
            var header = Path.Join(dir.FullName, "externals", "miniaudio", "miniaudio.h");

            if (File.Exists(header))
            {
                return (dir, new FileInfo(header));
            }
        }

        throw new GeneratorException(
            $"externals/miniaudio/miniaudio.h not found above {start}. Run \"git submodule update --init\".");
    }
    #endregion
}
