// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

// Checks the packed Xanadu.Audio.Miniaudio.Bindings as an application sees it: the native library loads from the
// package, the layout catalog answers, and an engine without a device starts and stops. Any failure throws, which
// ends the process with a non-zero exit code.

using System;
using System.Runtime.InteropServices;
using Xanadu.Audio.Miniaudio.Bindings;
using static Xanadu.Audio.Miniaudio.Bindings.Ma;

unsafe
{
    Console.WriteLine($"miniaudio {Marshal.PtrToStringUTF8((nint)VersionString())}, {RuntimeInformation.RuntimeIdentifier}, .NET {Environment.Version}");

    // Opaque structs read their size from the catalog of the native library.
    if (MaDevice.SizeOf == 0 || MaEngine.AlignOf == 0)
    {
        throw new InvalidOperationException("The layout catalog of the native library returned 0.");
    }

    MaEngineConfig config = EngineConfigInit();
    config.noDevice = true;
    config.channels = 2;
    config.sampleRate = 48000;

    MaEngine* engine = MaEngine.Alloc();

    try
    {
        EngineInit(in config, engine).ThrowIfFailed();
        EngineUninit(engine);
    }
    finally
    {
        MaEngine.Free(engine);
    }

    Console.WriteLine("The package works.");
}
