// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Xanadu.Audio.Miniaudio.Bindings;

/// <summary>
/// Provides extension methods for the result codes of miniaudio.
/// </summary>
public static unsafe class MaResultExtensions
{
    /// <summary>
    /// Throws a <see cref="MaException"/> if a call failed.
    /// </summary>
    /// <param name="result">The result of the call.</param>
    /// <param name="call">The call, for the message; the compiler fills it in.</param>
    /// <exception cref="MaException"><paramref name="result"/> is not <see cref="MaResult.Success"/>.</exception>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static void ThrowIfFailed(
        this MaResult result,
        [CallerArgumentExpression(nameof(result))] string? call = null)
    {
        if (result != MaResult.Success)
        {
            Throw(result, call);
        }
    }

    /// <summary>
    /// Gets the description of a result code from <c>ma_result_description</c>.
    /// </summary>
    /// <param name="result">The result code.</param>
    /// <returns>The description, e.g. "Invalid argument".</returns>
    public static string Description(this MaResult result) =>
        Marshal.PtrToStringUTF8((nint)Ma.ResultDescription(result)) ?? result.ToString();

    #region Implementation
    [DoesNotReturn]
    private static void Throw(MaResult result, string? call) =>
        throw new MaException(
            result,
            $"{call ?? "miniaudio call"} failed with error ({result}): {result.Description()}");
    #endregion
}
