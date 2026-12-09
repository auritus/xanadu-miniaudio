// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;

namespace Xanadu.Audio.Miniaudio.Bindings;

/// <summary>
/// Represents a failed miniaudio call.
/// </summary>
/// <param name="result">The result code of the call.</param>
/// <param name="message">The message; <see langword="null"/> for the description of <paramref name="result"/>.</param>
public sealed class MaException(
    MaResult result,
    string? message = null)
    : Exception(message ?? $"miniaudio: {result.Description()} ({result})")
{
    /// <summary>
    /// Gets the result code of the failed call.
    /// </summary>
    public MaResult Result { get; } = result;
}
