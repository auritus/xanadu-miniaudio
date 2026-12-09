// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using Xanadu.Audio.Miniaudio.Generator.Model;

namespace Xanadu.Audio.Miniaudio.Generator.Extensions;

/// <summary>
/// Provides extension methods for <see cref="PlatformTarget"/>.
/// </summary>
internal static class PlatformTargetExtensions
{
    extension(PlatformTarget platformTarget)
    {
        /// <summary>
        /// Gets the target triple for clang.
        /// </summary>
        /// <returns>The target triple, e.g. <c>x86_64-pc-windows-msvc</c>.</returns>
        /// <exception cref="ArgumentOutOfRangeException">The target is unknown.</exception>
        public string GetPlatformString() => platformTarget switch
        {
            PlatformTarget.X86_64_PC_Windows_Msvc => "x86_64-pc-windows-msvc",
            PlatformTarget.AArch64_PC_Windows_Msvc => "aarch64-pc-windows-msvc",
            PlatformTarget.X86_64_Unknown_Linux_Gnu => "x86_64-unknown-linux-gnu",
            PlatformTarget.AArch64_Unknown_Linux_Gnu => "aarch64-unknown-linux-gnu",
            PlatformTarget.X86_64_Apple_Darwin => "x86_64-apple-darwin",
            PlatformTarget.AArch64_Apple_Darwin => "aarch64-apple-darwin",
            PlatformTarget.AArch64_Linux_Android => "aarch64-linux-android",
            PlatformTarget.X86_64_Linux_Android => "x86_64-linux-android",
            PlatformTarget.Arm64_Apple_IOS => "arm64-apple-ios",
            PlatformTarget.Arm64_Apple_IOS_Simulator => "arm64-apple-ios-simulator",
            PlatformTarget.X86_64_Apple_IOS_Simulator => "x86_64-apple-ios-simulator",
            _ => throw new ArgumentOutOfRangeException(nameof(platformTarget), platformTarget, "Unknown platform target."),
        };
    }
}
