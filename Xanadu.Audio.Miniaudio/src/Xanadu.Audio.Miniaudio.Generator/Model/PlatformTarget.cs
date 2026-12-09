// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

namespace Xanadu.Audio.Miniaudio.Generator.Model;

/// <summary>
/// Specifies the supported targets. All of them are 64-bit; <c>GetPlatformString()</c> gets the target triple.
/// </summary>
internal enum PlatformTarget
{
    X86_64_PC_Windows_Msvc,
    AArch64_PC_Windows_Msvc,
    X86_64_Unknown_Linux_Gnu,
    AArch64_Unknown_Linux_Gnu,
    X86_64_Apple_Darwin,
    AArch64_Apple_Darwin,
    AArch64_Linux_Android,
    X86_64_Linux_Android,
    Arm64_Apple_IOS,
    Arm64_Apple_IOS_Simulator,
    X86_64_Apple_IOS_Simulator,
}
