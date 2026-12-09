// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Xanadu.Audio.Miniaudio.Generator.Model;

/// <summary>
/// Represents a valid C# namespace, e.g. <c>Xanadu.Audio.Miniaudio.Bindings</c>.
/// </summary>
internal readonly partial record struct Namespace
{
    /// <summary>
    /// Gets the namespace as text.
    /// </summary>
    public string Value { get; }

    /// <summary>
    /// Creates a namespace from text.
    /// </summary>
    /// <param name="value">The text, e.g. <c>My.Company.Audio</c>.</param>
    /// <param name="namespace">The namespace, or the default value if <paramref name="value"/> is invalid.</param>
    /// <returns><see langword="true"/> if <paramref name="value"/> is a valid namespace; otherwise, <see langword="false"/>.</returns>
    public static bool TryCreate([NotNullWhen(true)] string? value, out Namespace @namespace)
    {
        var isValid = value is not null && ValidNamespace().IsMatch(value);

        @namespace = isValid ? new Namespace(value!) : default;

        return isValid;
    }

    #region Overrides
    /// <inheritdoc/>
    public override string ToString() => Value;
    #endregion

    #region Implementation
    private Namespace(string value) => Value = value;

    [GeneratedRegex(@"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$")]
    private static partial Regex ValidNamespace();
    #endregion
}
