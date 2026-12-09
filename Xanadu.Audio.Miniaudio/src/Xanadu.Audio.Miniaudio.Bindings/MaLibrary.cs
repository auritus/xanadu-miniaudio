// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.IO;
using System.Runtime.InteropServices;

namespace Xanadu.Audio.Miniaudio.Bindings;

/// <summary>
/// Loads the native miniaudio library once; <c>Ma</c> and <c>MaLayout</c> resolve their function pointers from it.
/// Nothing is bound via DllImport.
/// </summary>
/// <remarks>
/// <see cref="NativeLibrary.Load(string, System.Reflection.Assembly, DllImportSearchPath?)"/> probes like DllImport:
/// the application directory, <c>runtimes/&lt;rid&gt;/native</c> from the deps file, and a resolver registered with
/// <see cref="NativeLibrary.SetDllImportResolver"/> for this assembly (to load the library from another path).
/// </remarks>
internal static class MaLibrary
{
    /// <summary>
    /// The name of the native library, without prefix and extension.
    /// </summary>
    public const string Name = "xanadu-miniaudio";

    /// <summary>
    /// Gets the handle of the loaded native library.
    /// </summary>
    /// <exception cref="DllNotFoundException">The native library cannot be found.</exception>
    public static nint Handle { get; } = Load();

    /// <summary>
    /// Gets the address of a function or variable of the native library.
    /// </summary>
    /// <param name="export">The name of the export, e.g. <c>ma_engine_init</c>.</param>
    /// <returns>The address, or 0 if the library does not export it.</returns>
    public static nint GetExport(string export) =>
        NativeLibrary.TryGetExport(Handle, export, out nint address) ? address : 0;

    private static nint Load()
    {
        if (OperatingSystem.IsIOS() || OperatingSystem.IsTvOS())
        {
            // The package's xcframework: the app embeds xanadu-miniaudio.framework and finds it through its rpath.
            if (NativeLibrary.TryLoad($"@rpath/{Name}.framework/{Name}", out nint framework))
            {
                return framework;
            }

            // A static build linked into the app: the functions live in the main program.
            if (NativeLibrary.TryGetExport(NativeLibrary.GetMainProgramHandle(), "ma_version", out _))
            {
                return NativeLibrary.GetMainProgramHandle();
            }
        }

        // Package reference: the deps.json points into runtimes/<rid>/native; also the app directory and resolvers.
        if (NativeLibrary.TryLoad(Name, typeof(MaLibrary).Assembly, null, out nint library))
        {
            return library;
        }

        // Project reference: the same tree is copied to the output, but no deps.json entry points into it.
        var local = Path.Combine(AppContext.BaseDirectory, "runtimes", PortableRid, "native", FileName);

        if (NativeLibrary.TryLoad(local, out library))
        {
            return library;
        }

        throw new DllNotFoundException(
            $"Native library '{Name}' not found (also not at {local}). Build it with \"dotnet run build.cs -- native\" (xanadu-miniaudio/), " +
            $"or register a resolver with NativeLibrary.SetDllImportResolver for {typeof(MaLibrary).Assembly.GetName().Name}.");
    }

    /// <summary>
    /// Gets the portable RID of this process (win-x64, linux-arm64, linux-musl-x64, ...).
    /// <see cref="RuntimeInformation.RuntimeIdentifier"/> is a distribution RID (ubuntu.24.04-x64, alpine.3.20-x64)
    /// on .NET builds from Linux distributions.
    /// </summary>
    private static string PortableRid =>
        (OperatingSystem.IsWindows() ? "win" :
         // Mac Catalyst also reports iOS, so it comes first.
         OperatingSystem.IsMacCatalyst() ? "maccatalyst" :
         OperatingSystem.IsMacOS() ? "osx" :
         OperatingSystem.IsIOS() ? "ios" :
         OperatingSystem.IsTvOS() ? "tvos" :
         OperatingSystem.IsAndroid()
            ? "android"
            : IsMusl
                ? "linux-musl"
                : "linux") +
                    "-" + RuntimeInformation.ProcessArchitecture.ToString().ToLowerInvariant();

    /// <summary>
    /// Gets a value indicating whether this is Linux with musl instead of glibc (Alpine); a glibc library does not load there.
    /// </summary>
    private static bool IsMusl =>
        RuntimeInformation.RuntimeIdentifier.Contains("musl", StringComparison.Ordinal) ||
        RuntimeInformation.RuntimeIdentifier.StartsWith("alpine", StringComparison.Ordinal);

    /// <summary>
    /// Gets the platform's file name of the library: xanadu-miniaudio.dll, libxanadu-miniaudio.so,
    /// libxanadu-miniaudio.dylib.
    /// </summary>
    private static string FileName =>
        OperatingSystem.IsWindows()
            ? Name + ".dll"
            : OperatingSystem.IsMacOS() || OperatingSystem.IsIOS() || OperatingSystem.IsTvOS() || OperatingSystem.IsMacCatalyst()
                ? "lib" + Name + ".dylib"
                : "lib" + Name + ".so";
}
