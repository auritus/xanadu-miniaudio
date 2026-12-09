// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using Xunit;
using static Xanadu.Audio.Miniaudio.Bindings.Ma;

namespace Xanadu.Audio.Miniaudio.Bindings.Tests;

public unsafe class ApiTests
{
    private const uint Channels = 2;
    private const uint SampleRate = 48000;

    [Fact]
    public void VersionMatchesHeader()
    {
        uint major, minor, revision;
        Version(&major, &minor, &revision);
        Assert.Equal((uint)MA_VERSION_MAJOR, major);
        Assert.Equal((uint)MA_VERSION_MINOR, minor);
        Assert.Equal((uint)MA_VERSION_REVISION, revision);
        Assert.Equal($"{major}.{minor}.{revision}", Marshal.PtrToStringUTF8((nint)VersionString()));
    }

    /// <summary>
    /// The package version starts with the miniaudio version (MiniaudioVersion in the generated Directory.Build.props).
    /// </summary>
    [Fact]
    public void VersionMatchesPackage()
    {
        string? packaged = typeof(Ma).Assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyMetadataAttribute), inherit: false)
            .Cast<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "MiniaudioVersion")?.Value;
        Assert.Equal($"{MA_VERSION_MAJOR}.{MA_VERSION_MINOR}.{MA_VERSION_REVISION}", packaged);
    }

    [Fact]
    public void ThrowIfFailedReportsDescription()
    {
        var e = Assert.Throws<MaException>(() => MaResult.InvalidArgs.ThrowIfFailed());
        Assert.Equal(MaResult.InvalidArgs, e.Result);
        Assert.Contains("Invalid argument", e.Message);
    }

    [Fact]
    public void IsLoadedUsesCNames()
    {
        Assert.True(IsLoaded("ma_engine_init"));
        Assert.False(IsLoaded("ma_does_not_exist"));
    }

    /// <summary>
    /// Span overloads: the count parameter comes from the span length.
    /// </summary>
    [Fact]
    public void SpanOverloadsPassLength()
    {
        Span<MaBackend> backends = stackalloc MaBackend[MA_BACKEND_COUNT];
        GetEnabledBackends(backends, out nuint count).ThrowIfFailed();
        Assert.InRange(count, 1u, (nuint)MA_BACKEND_COUNT);
        Assert.Contains(MaBackend.Null, backends[..(int)count].ToArray());

        Span<byte> channelMap = stackalloc byte[2];
        ChannelMapInitStandard(MaStandardChannelMap.Default, channelMap, 2);
        Assert.Equal((byte)MaChannelPosition.FrontLeft, channelMap[0]);
        Assert.Equal((byte)MaChannelPosition.FrontRight, channelMap[1]);
        Assert.True(ChannelMapIsValid(channelMap));

        Span<byte> text = stackalloc byte[64];
        nuint length = ChannelMapToString(channelMap, text);
        Assert.Equal("CHANNEL_FRONT_LEFT CHANNEL_FRONT_RIGHT", System.Text.Encoding.UTF8.GetString(text[..(int)length]));
    }

    /// <summary>
    /// Engine without a device: a sine sound is mixed and pulled with EngineReadPcmFrames.
    /// </summary>
    [Fact]
    public void EngineMixesWaveform()
    {
        // miniaudio keeps pointers into these objects, so they live in native memory and never move.
        var engine = MaEngine.Alloc();
        var waveform = MaWaveform.Alloc();
        var sound = MaSound.Alloc();
        try
        {
            MaEngineConfig engineConfig = EngineConfigInit();
            engineConfig.noDevice = true;
            engineConfig.channels = Channels;
            engineConfig.sampleRate = SampleRate;
            EngineInit(in engineConfig, engine).ThrowIfFailed();

            MaWaveformConfig waveConfig = WaveformConfigInit(MaFormat.F32, Channels, SampleRate, MaWaveformType.Sine, 0.5, 440);
            WaveformInit(in waveConfig, waveform).ThrowIfFailed();
            SoundInitFromDataSource(engine, waveform, MaSoundFlags.NoSpatialization, null, sound).ThrowIfFailed();
            SoundStart(sound).ThrowIfFailed();
            Assert.True(SoundIsPlaying(sound));

            float[] frames = new float[480 * Channels];
            ulong read;
            fixed (float* p = frames)
            {
                EngineReadPcmFrames(engine, p, 480, out read).ThrowIfFailed();
            }
            Assert.Equal(480ul, read);
            Assert.Contains(frames, s => MathF.Abs(s) > 0.1f);

            SoundUninit(sound);
            WaveformUninit(waveform);
            EngineUninit(engine);
        }
        finally
        {
            MaSound.Free(sound);
            MaWaveform.Free(waveform);
            MaEngine.Free(engine);
        }
    }

    [Fact]
    public void FlagEnumsFormatAsFlags()
    {
        Assert.Equal("Decode, Async", (MaSoundFlags.Decode | MaSoundFlags.Async).ToString());
    }

    /// <summary>
    /// Writes and reads a WAV file with a non-ASCII name through the string overloads. On Windows they call the
    /// UTF-16 <c>...W</c> functions, because miniaudio opens <c>char*</c> paths with the ANSI code page there.
    /// </summary>
    [Fact]
    public void StringOverloadsHandleUnicodePaths()
    {
        string path = Path.Combine(Path.GetTempPath(), $"miniaudio-tön-測試-{Guid.NewGuid():N}.wav");
        var encoder = MaEncoder.Alloc();
        var decoder = MaDecoder.Alloc();
        try
        {
            MaEncoderConfig encoderConfig = EncoderConfigInit(MaEncodingFormat.Wav, MaFormat.S16, 1, SampleRate);
            EncoderInitFile(path, in encoderConfig, encoder).ThrowIfFailed();

            short[] samples = Enumerable.Range(0, 1000).Select(i => (short)(i * 30)).ToArray();
            ulong written;
            fixed (short* p = samples)
            {
                EncoderWritePcmFrames(encoder, p, (ulong)samples.Length, out written).ThrowIfFailed();
            }
            Assert.Equal((ulong)samples.Length, written);
            EncoderUninit(encoder);
            Assert.True(File.Exists(path));

            MaDecoderConfig decoderConfig = DecoderConfigInit(MaFormat.S16, 1, SampleRate);
            DecoderInitFile(path, in decoderConfig, decoder).ThrowIfFailed();
            DecoderGetLengthInPcmFrames(decoder, out ulong length).ThrowIfFailed();
            Assert.Equal((ulong)samples.Length, length);

            short[] decoded = new short[samples.Length];
            ulong read;
            fixed (short* p = decoded)
            {
                DecoderReadPcmFrames(decoder, p, (ulong)decoded.Length, out read).ThrowIfFailed();
            }
            Assert.Equal((ulong)decoded.Length, read);
            Assert.Equal(samples, decoded);
            DecoderUninit(decoder);
        }
        finally
        {
            MaDecoder.Free(decoder);
            MaEncoder.Free(encoder);
            File.Delete(path);
        }
    }

    /// <summary>
    /// String overloads without a <c>...W</c> twin encode UTF-8 on every platform (elsewhere all string overloads do).
    /// </summary>
    [Fact]
    public void StringOverloadsPassUtf8()
    {
        GetBackendFromName("Null", out MaBackend backend).ThrowIfFailed();
        Assert.Equal(MaBackend.Null, backend);
        Assert.Equal(MaResult.InvalidArgs, GetBackendFromName("no such backend", out _));
    }

    /// <summary>
    /// A real device on the null backend: exercises the opaque MaContext/MaDevice (native size, field accessors),
    /// an [UnmanagedCallersOnly] data callback on miniaudio's audio thread and MaUserData.
    /// </summary>
    [Fact]
    public void NullBackendDeviceCallsDataCallback()
    {
        MaContext* context = MaContext.Alloc();
        MaDevice* device = MaDevice.Alloc();
        var state = new PlaybackState();

        using var userData = new MaUserData<PlaybackState>(state);

        try
        {
            MaContextConfig contextConfig = ContextConfigInit();
            ContextInit([MaBackend.Null], in contextConfig, context).ThrowIfFailed();

            MaDeviceConfig config = DeviceConfigInit(MaDeviceType.Playback);
            config.playback.format = MaFormat.F32;
            config.playback.channels = Channels;
            config.sampleRate = SampleRate;
            config.dataCallback = &OnData;
            config.pUserData = userData;
            DeviceInit(context, in config, device).ThrowIfFailed();

            // Opaque accessors read the fields at native offsets.
            Assert.Equal((nint)userData, (nint)device->pUserData);
            Assert.Equal(SampleRate, device->sampleRate);
            Assert.Equal(Channels, device->playback.channels);
            Assert.Equal((nint)context, (nint)device->pContext);
            Assert.False(device->noClip);

            DeviceStart(device).ThrowIfFailed();
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (Volatile.Read(ref state.FramesPlayed) < SampleRate / 10 && DateTime.UtcNow < deadline)
            {
                Thread.Sleep(10);
            }
            DeviceStop(device).ThrowIfFailed();
            Assert.True(Volatile.Read(ref state.FramesPlayed) >= SampleRate / 10);

            DeviceUninit(device);
            ContextUninit(context).ThrowIfFailed();
        }
        finally
        {
            MaDevice.Free(device);
            MaContext.Free(context);
        }
    }

    private sealed class PlaybackState
    {
        public long FramesPlayed;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnData(MaDevice* pDevice, void* pOutput, void* pInput, uint frameCount) =>
        Interlocked.Add(ref MaUserData<PlaybackState>.FromNativePointer(pDevice->pUserData).FramesPlayed, frameCount);
}
