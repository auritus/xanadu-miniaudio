#!/usr/bin/env dotnet

// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

#nullable enable

// Build entry point for local builds and CI. Needs only the .NET SDK (plus CMake and a C compiler for "native").
//
//   dotnet run build.cs -- native [--rid <rid>] [--configuration Release]
//       Builds xanadu-miniaudio into xanadu-miniaudio/bin/runtimes/<rid>/native/ (the NuGet layout). Default RID: this machine.
//       win-x64, win-arm64          Visual Studio generator (CMake from PATH or from Visual Studio).
//       linux-x64, linux-arm64      Host compiler; the other architecture with <arch>-linux-gnu-gcc (cross).
//       osx-x64, osx-arm64          Apple clang with CMAKE_OSX_ARCHITECTURES. --macos-min sets the minimum macOS
//                                   version (default 12.0).
//       android-arm64, android-x64  Android NDK from ANDROID_NDK_HOME or ANDROID_NDK_ROOT.
//       ios                         macOS with Xcode: device (arm64) and simulator (arm64 + x86_64) frameworks, combined into
//                                   xanadu-miniaudio/bin/native/ios/xanadu-miniaudio.xcframework. --ios-min sets the
//                                   minimum iOS version (default 12.2).
//
//   dotnet run build.cs -- generate [catalog | bindings | all] [--namespace <ns>] [--output <path>]
//       Runs Xanadu.Audio.Miniaudio.Generator. After "catalog", build the native library again.
//
//   dotnet run build.cs -- test
//       Runs Xanadu.Audio.Miniaudio.Bindings.Tests against the native library of this machine.
//
//   dotnet run build.cs -- pack
//       Packs Xanadu.Audio.Miniaudio.Bindings with the native libraries in xanadu-miniaudio/bin into artifacts/.
//
//   dotnet run build.cs -- package-test
//       Runs Xanadu.Audio.Miniaudio.Bindings.PackageTest, which references the package in artifacts/, for every
//       target framework of the bindings.

using System.Diagnostics;
using System.Runtime.InteropServices;

var root = Path.GetDirectoryName(Path.GetFullPath(AppContext.GetData("EntryPointFilePath") as string ?? "build.cs"))!;
var nativeDir = Path.Join(root, "xanadu-miniaudio");
var solution = Path.Join(root, "Xanadu.Audio.Miniaudio.slnx");
var bindingsProject = Path.Join(root, "Xanadu.Audio.Miniaudio", "src", "Xanadu.Audio.Miniaudio.Bindings", "Xanadu.Audio.Miniaudio.Bindings.csproj");
var packageTestDir = Path.Join(root, "Xanadu.Audio.Miniaudio", "tests", "Xanadu.Audio.Miniaudio.Bindings.PackageTest");

if (args.Length == 0)
{
    return Usage();
}

try
{
    // The portable RID of this machine (win-x64, linux-arm64, ...). RuntimeInformation.RuntimeIdentifier is a
    // distribution RID (ubuntu.24.04-x64) on .NET builds from Linux distributions.
    var rid = (
        OperatingSystem.IsWindows()
        ? "win"
        : OperatingSystem.IsMacOS()
            ? "osx"
            : "linux")
        + "-" + RuntimeInformation.OSArchitecture.ToString().ToLowerInvariant();

    return args[0] switch
    {
        "native" => Native(Option("--rid") ?? rid, Option("--configuration") ?? "Release"),
        "generate" => Run("dotnet", ["run", "--project", Path.Combine(root, "Xanadu.Audio.Miniaudio", "src", "Xanadu.Audio.Miniaudio.Generator"), "--", .. args.Length > 1 ? args[1..] : ["all"]]),
        "test" => Run("dotnet", ["test", solution]),
        "pack" => Run("dotnet", ["pack", bindingsProject, "-c", "Release", "-o", Path.Join(root, "artifacts")]),
        "package-test" => PackageTest(),
        _ => Usage(),
    };
}
catch (BuildException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

int Native(string rid, string configuration)
{
    List<string> config = [];

    var parts = rid.Split('-');
    var isArmHost = RuntimeInformation.OSArchitecture == Architecture.Arm64;

    (string os, string arch) = (parts[0], parts.Length > 1 ? parts[1] : "");

    switch (os)
    {
        case "ios":
            return NativeIos(configuration);

        case "win" when OperatingSystem.IsWindows() && arch is "x64" or "arm64":
            config.AddRange([
                "-A",
                arch == "x64" ? "x64" : "ARM64"
            ]);

            break;

        case "linux" when OperatingSystem.IsLinux() && arch is "x64" or "arm64":
            config.Add($"-DCMAKE_BUILD_TYPE={configuration}");

            if ((arch == "arm64") != isArmHost)
            {
                // Cross build, e.g. with the Ubuntu packages gcc-aarch64-linux-gnu / gcc-x86-64-linux-gnu.

                var triple = arch == "arm64"
                    ? "aarch64-linux-gnu"
                    : "x86_64-linux-gnu";

                config.AddRange([
                    "-DCMAKE_SYSTEM_NAME=Linux",
                    $"-DCMAKE_SYSTEM_PROCESSOR={triple.Split('-')[0]}",
                    $"-DCMAKE_C_COMPILER={triple}-gcc"
                ]);
            }

            break;

        case "osx" when OperatingSystem.IsMacOS() && arch is "x64" or "arm64":
            config.AddRange(
            [
                $"-DCMAKE_BUILD_TYPE={configuration}",
                $"-DCMAKE_OSX_ARCHITECTURES={(arch == "x64" ? "x86_64" : "arm64")}",
                // Without it the dylib requires the macOS version of the build machine's SDK.
                $"-DCMAKE_OSX_DEPLOYMENT_TARGET={Option("--macos-min") ?? "12.0"}",
            ]);

            break;

        case "android" when arch is "x64" or "arm64":
            var ndk = Environment.GetEnvironmentVariable("ANDROID_NDK_HOME")
                ?? Environment.GetEnvironmentVariable("ANDROID_NDK_ROOT")
                ?? throw new BuildException("Set ANDROID_NDK_HOME or ANDROID_NDK_ROOT to the Android NDK.");

            config.AddRange(
            [
                $"-DCMAKE_BUILD_TYPE={configuration}",
                $"-DCMAKE_TOOLCHAIN_FILE={Path.Combine(ndk, "build", "cmake", "android.toolchain.cmake")}",
                $"-DANDROID_ABI={(arch == "x64" ? "x86_64" : "arm64-v8a")}",
                "-DANDROID_PLATFORM=android-21",
                // 16 KB page sizes (required by Google Play): the default from NDK r28 on, needed explicitly for r27.
                "-DANDROID_SUPPORT_FLEXIBLE_PAGE_SIZES=ON",
                "-DCMAKE_SHARED_LINKER_FLAGS=-Wl,-z,max-page-size=16384",
            ]);

            if (OperatingSystem.IsWindows())
            {
                // The Visual Studio generator cannot use the NDK toolchain.
                config.AddRange(["-G", "Ninja"]);
            }

            break;

        default:
            throw new BuildException(
                $"Cannot build {rid} on this machine. Supported: win-x64/arm64 on Windows, linux-x64/arm64 on Linux, " +
                 "osx-x64/arm64 and ios on macOS, android-x64/arm64 anywhere with the NDK. Only 64-bit targets are supported.");
    }

    var install = Path.Join(nativeDir, "bin", "runtimes", rid, "native");

    CMake(rid, config, configuration, install);
    Console.WriteLine($"Built {rid} into {install}");
    return 0;
}

// iOS apps cannot ship a loose dylib: the library becomes a framework per slice (device, simulator), and both go into
// one xcframework, which the NuGet package's buildTransitive targets add to iOS apps as NativeReference.
int NativeIos(string configuration)
{
    if (!OperatingSystem.IsMacOS())
    {
        throw new BuildException("Building for iOS needs macOS with Xcode.");
    }

    string[] common =
    [
        "-DCMAKE_SYSTEM_NAME=iOS",
        $"-DCMAKE_OSX_DEPLOYMENT_TARGET={Option("--ios-min") ?? "12.2"}",
        $"-DCMAKE_BUILD_TYPE={configuration}",
    ];

    // One binary per platform: the simulator framework holds both simulator architectures.
    (string Name, string[] Args)[] slices =
    [
        ("ios-arm64", ["-DCMAKE_OSX_SYSROOT=iphoneos", "-DCMAKE_OSX_ARCHITECTURES=arm64"]),
        ("iossimulator", ["-DCMAKE_OSX_SYSROOT=iphonesimulator", "-DCMAKE_OSX_ARCHITECTURES=arm64;x86_64"]),
    ];

    List<string> createArgs = ["-create-xcframework"];

    foreach ((string name, string[] sliceArgs) in slices)
    {
        var staging = Path.Combine(nativeDir, "build", name, "install");

        CMake(name, [.. common, .. sliceArgs], configuration, staging);
        createArgs.AddRange(["-framework", Path.Combine(staging, "xanadu-miniaudio.framework")]);
    }

    var output = Path.Combine(nativeDir, "bin", "native", "ios", "xanadu-miniaudio.xcframework");

    if (Directory.Exists(output))
    {
        Directory.Delete(output, recursive: true);
    }

    createArgs.AddRange(["-output", output]);

    Check(Run("xcodebuild", createArgs), "xcodebuild -create-xcframework");
    Console.WriteLine($"Built ios into {output}");
    return 0;
}

// Runs the package test once per target framework of the bindings, against the package in artifacts/.
int PackageTest()
{
    if (!Directory.EnumerateFiles(Path.Join(root, "artifacts"), "Xanadu.Audio.Miniaudio.Bindings.*.nupkg").Any())
    {
        throw new BuildException("No package in artifacts/. Run \"dotnet run build.cs -- pack\" first.");
    }

    // The test restores into a folder of its own; drop the previous package, which may have the same version.
    var restored = Path.Join(packageTestDir, "obj", "packages", "xanadu.audio.miniaudio.bindings");

    if (Directory.Exists(restored))
    {
        Directory.Delete(restored, recursive: true);
    }

    var frameworks = RunQuiet("dotnet", ["msbuild", bindingsProject, "-getProperty:TargetFrameworks"])?.Trim()
        ?? throw new BuildException("Could not read the target frameworks of the bindings.");

    foreach (var framework in frameworks.Split(';', StringSplitOptions.RemoveEmptyEntries))
    {
        Check(Run("dotnet", ["run", "--project", packageTestDir, "-f", framework]), $"Package test ({framework})");
    }

    return 0;
}

// Configures, builds and installs one CMake build tree (xanadu-miniaudio/build/<name>).
void CMake(string name, IEnumerable<string> configureArgs, string configuration, string install)
{
    var cmake = FindCMake();
    var build = Path.Combine(nativeDir, "build", name);

    Check(Run(cmake, ["-S", nativeDir, "-B", build, .. configureArgs]), "CMake configure");
    Check(Run(cmake, ["--build", build, "--config", configuration, "--parallel"]), "CMake build");
    Check(Run(cmake, ["--install", build, "--config", configuration, "--prefix", install]), "CMake install");
}

// CMake from PATH, else the one that ships with Visual Studio ("C++ CMake tools for Windows").
string FindCMake()
{
    if (!OperatingSystem.IsWindows() || RunQuiet("cmake", ["--version"]) is not null)
    {
        return "cmake";
    }

    var vswhere = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86),
        "Microsoft Visual Studio",
        "Installer",
        "vswhere.exe");

    var found = File.Exists(vswhere)
        ? RunQuiet(vswhere, ["-latest", "-prerelease", "-products", "*", "-find", @"Common7\IDE\CommonExtensions\Microsoft\CMake\CMake\bin\cmake.exe"])?.Split('\n')[0].Trim()
        : default;

    return string.IsNullOrEmpty(found)
        ? throw new BuildException("CMake not found. Install it or the Visual Studio component \"C++ CMake tools for Windows\".")
        : found;
}

string? Option(string name)
{
    var index = Array.IndexOf(args, name);

    return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
}

int Run(string fileName, IEnumerable<string> arguments)
{
    try
    {
        using var process = Process.Start(
            new ProcessStartInfo(fileName, arguments)
            {
                WorkingDirectory = root
            }) ?? throw new BuildException($"Could not start {fileName}.");

        process.WaitForExit();

        return process.ExitCode;
    }
    catch (System.ComponentModel.Win32Exception e)
    {
        throw new BuildException($"Could not start {fileName}: {e.Message}. Is it installed and on PATH?");
    }
}

string? RunQuiet(string fileName, IEnumerable<string> arguments)
{
    try
    {
        using var process = Process.Start(
            new ProcessStartInfo(fileName, arguments)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true
            })!;

        // Drain stderr, or a process that writes a lot to it blocks on the full pipe.
        process.ErrorDataReceived += (_, _) => { };
        process.BeginErrorReadLine();

        var output = process.StandardOutput.ReadToEnd();

        process.WaitForExit();

        return process.ExitCode == 0 ? output : null;
    }
    catch (System.ComponentModel.Win32Exception)
    {
        return null;
    }
}

static void Check(int exitCode, string step)
{
    if (exitCode != 0)
    {
        throw new BuildException($"{step} failed (exit code {exitCode}).");
    }
}

static int Usage()
{
    Console.Error.WriteLine("Usage: dotnet run build.cs -- native [--rid <rid>] [--configuration Release] | generate [catalog|bindings|all] [--namespace <ns>] [--output <path>] | test | pack | package-test");
    return 1;
}

internal sealed class BuildException(string message) : Exception(message);
