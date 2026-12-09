// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;

namespace Xanadu.Audio.Miniaudio.Generator;

/// <summary>
/// Represents a failure whose message is meant for the user. The generator prints the message without a stack trace
/// and exits with code 1.
/// </summary>
/// <param name="message">The message for the user.</param>
internal class GeneratorException(string message) : Exception(message);
