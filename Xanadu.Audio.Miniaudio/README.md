# Xanadu.Audio.Miniaudio.Bindings

C# bindings for [miniaudio](https://miniaud.io) for .NET 10 and .NET 11 on Windows, Linux, macOS, Android and iOS
(64-bit), with the native library included.

- One assembly for all platforms. Structs whose layout differs between platforms (`MaDevice`, `MaContext`, ...) are
  opaque; their size and field offsets come from a layout catalog in the native library.
- No DllImport and no marshalling: every function is a `delegate* unmanaged` pointer, resolved once.
- PascalCase names (`ma_engine_init` → `Ma.EngineInit`), overloads with `string`, `in`/`out`/`ref`, `Span<T>` and
  flags enums, `MaBool32` with implicit `bool` conversion, `MaUserData` for callbacks.

## Breaking change in 0.11.25.2

With revision 2, unfortunately, a breaking change was introduced by generating struct fields with PascalCase
names instead of camelCase; two constants lost their C names, too. This was done to follow the .NET naming
guidelines and to avoid confusion with the C API. It is meant to be the only breaking change of the C# names:
later versions keep them.

| Before (0.11.25.1) | Now (0.11.25.2) |
| --- | --- |
| `config.pUserData`, `config.dataCallback` | `config.PUserData`, `config.DataCallback` |
| `config.playback.format`, `device->sampleRate` | `config.Playback.Format`, `device->SampleRate` |
| `biquad._pHeap` (leading underscore) | `biquad.PHeap` |
| `MA_BACKEND_COUNT` | `BackendCount` |
| `MA_JOB_TYPE_RESOURCE_MANAGER_QUEUE_FLAG_NON_BLOCKING` | `JobTypeResourceManagerQueueFlagNonBlocking` |

Functions, their parameters, types and enums are unchanged. For most code the compiler errors after the update name
every place to change: capitalize the first letter of the field.

## Example

```csharp
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Xanadu.Audio.Miniaudio.Bindings;
using static Xanadu.Audio.Miniaudio.Bindings.Ma;

unsafe
{
    // miniaudio keeps pointers into its objects: Alloc() places them in native memory.
    var engine = MaEngine.Alloc();
    var sound = MaSound.Alloc();

    EngineInit(null, engine).ThrowIfFailed();
    SoundInitFromFile(engine, "music.flac", MaSoundFlags.Decode, null, null, sound).ThrowIfFailed();
    SoundStart(sound).ThrowIfFailed();

    while (!SoundAtEnd(sound))
    {
        Thread.Sleep(50);
    }

    SoundUninit(sound);
    EngineUninit(engine);
    MaSound.Free(sound);
    MaEngine.Free(engine);
}
```

Low-level output with an own data callback:

```csharp
MaDevice* device = MaDevice.Alloc();               // native size, also for opaque structs
MaDeviceConfig config = DeviceConfigInit(MaDeviceType.Playback);
config.Playback.Format = MaFormat.F32;
config.DataCallback = &OnData;
using var userData = new MaUserData<State>(state);        // dispose after DeviceUninit
config.PUserData = userData;
DeviceInit(null, in config, device).ThrowIfFailed();
DeviceStart(device).ThrowIfFailed();

[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
static void OnData(MaDevice* pDevice, void* pOutput, void* pInput, uint frameCount)
{
    var state = MaUserData<State>.FromNativePointer(pDevice->PUserData);   // no allocation on the audio thread
    // write frameCount frames to pOutput
}
```

## Notes

- Use opaque structs only through pointers (`MaDevice.Alloc()`/`Free()`), never by value.
- Strings: the `string` overloads use the UTF-16 `..._w` functions on Windows, so non-ASCII paths work there too.
- iOS: the package adds `xanadu-miniaudio.xcframework` to iOS apps automatically.
- The native library must be xanadu-miniaudio from this package; a build of plain miniaudio has no layout catalog
  and can therefore not determine the sizes and alignments of its structures.

## Documentation

Source, issues and documentation: [github.com/auritus/xanadu-miniaudio](https://github.com/auritus/xanadu-miniaudio).
The [generator](https://github.com/auritus/xanadu-miniaudio/blob/main/docs/generator.md) explains the C# names and
the overloads, the [layout catalog](https://github.com/auritus/xanadu-miniaudio/blob/main/docs/layout-catalog.md) the
opaque structs.

## License

MIT. miniaudio itself is public domain or MIT No Attribution, see THIRD-PARTY-NOTICES.md.
