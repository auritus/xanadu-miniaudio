// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Collections.Generic;

namespace Xanadu.Audio.Miniaudio.Generator.LayoutCatalog;

/// <summary>
/// Represents differences between the targets that no C# binding can cover, such as enum values or function
/// signatures that differ between platforms.
/// </summary>
internal sealed class LayoutException : GeneratorException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="LayoutException"/> class.
    /// </summary>
    /// <param name="errors">The differences, one message per difference.</param>
    public LayoutException(IReadOnlyList<string> errors)
        : base("The targets differ in ways no C# binding can cover:" + Environment.NewLine + string.Join(Environment.NewLine, errors))
    {
        Errors = errors;
    }

    /// <summary>
    /// Gets the differences, one message per difference.
    /// </summary>
    public IReadOnlyList<string> Errors { get; }
}
