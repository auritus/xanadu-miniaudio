// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

// Usage: dotnet run --project Xanadu.Audio.Miniaudio/src/Xanadu.Audio.Miniaudio.Sample [-- path/to/file.(wav|mp3|flac)]
// Without a file: a 440 Hz sine through a low-level MaDevice and an [UnmanagedCallersOnly] data callback.
// With a file: the high-level MaEngine plays it.
using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Xanadu.Audio.Miniaudio.Bindings;
using static Xanadu.Audio.Miniaudio.Bindings.Ma;

unsafe
{
    Console.WriteLine($"miniaudio {Marshal.PtrToStringUTF8((nint)VersionString())}");

    if (args.Length > 0)
    {
        PlayFile(args[0]);
    }
    else
    {
        PlaySine();
    }
}

static unsafe void PlayFile(string path)
{
    // miniaudio keeps pointers into its objects, so they live in native memory and never move.
    var engine = MaEngine.Alloc();
    var sound = MaSound.Alloc();
    try
    {
        EngineInit(null, engine).ThrowIfFailed();

        // string overload: UTF-16 path via SoundInitFromFileW on Windows, UTF-8 elsewhere.
        SoundInitFromFile(engine, path, MaSoundFlags.Decode, null, null, sound).ThrowIfFailed();
        SoundGetLengthInSeconds(sound, out float seconds).ThrowIfFailed();
        SoundStart(sound).ThrowIfFailed();

        Console.WriteLine($"Playing {Path.GetFileName(path)} ({seconds:F1} s), press Enter to stop.");
        while (!SoundAtEnd(sound) &&
               !(!Console.IsInputRedirected && Console.KeyAvailable && Console.ReadKey(true).Key == ConsoleKey.Enter))
        {
            Thread.Sleep(50);
        }

        SoundUninit(sound);
        EngineUninit(engine);
    }
    finally
    {
        MaSound.Free(sound);
        MaEngine.Free(engine);
    }
}

static unsafe void PlaySine()
{
    // MaDevice's layout differs per platform: it is opaque, with native size and field accessors.
    MaDevice* device = MaDevice.Alloc();
    MaWaveform* waveform = MaWaveform.Alloc();
    try
    {
        MaDeviceConfig config = DeviceConfigInit(MaDeviceType.Playback);
        config.playback.format = MaFormat.F32;
        config.playback.channels = 2;
        config.sampleRate = 48000;
        config.dataCallback = &OnData;
        config.pUserData = waveform;
        DeviceInit(null, in config, device).ThrowIfFailed();

        // The device may have picked other values; read them through the opaque accessors.
        MaWaveformConfig waveConfig = WaveformConfigInit(
            device->playback.format, device->playback.channels, device->sampleRate,
            MaWaveformType.Sine, amplitude: 0.2, frequency: 440);
        WaveformInit(in waveConfig, waveform).ThrowIfFailed();

        Span<byte> name = stackalloc byte[MA_MAX_DEVICE_NAME_LENGTH + 1];
        DeviceGetName(device, MaDeviceType.Playback, name, out nuint nameLength).ThrowIfFailed();
        string? backend = Marshal.PtrToStringUTF8((nint)GetBackendName(device->pContext->backend));
        Console.WriteLine($"Sine on '{Encoding.UTF8.GetString(name[..(int)nameLength])}' via {backend}, " +
                          $"{device->sampleRate} Hz, {device->playback.channels} channels.");

        DeviceStart(device).ThrowIfFailed();
        Thread.Sleep(2000);
        DeviceUninit(device);
        WaveformUninit(waveform);
    }
    finally
    {
        MaWaveform.Free(waveform);
        MaDevice.Free(device);
    }
}

// Runs on miniaudio's audio thread: no allocation, no locks, no managed exceptions escaping.
[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
static unsafe void OnData(MaDevice* pDevice, void* pOutput, void* pInput, uint frameCount) =>
    WaveformReadPcmFrames((MaWaveform*)pDevice->pUserData, pOutput, frameCount, null);
