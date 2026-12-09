# Xanadu.Audio.Miniaudio.Bindings

C# bindings for [miniaudio](https://miniaud.io) for .NET 10 and .NET 11 on Windows, Linux, macOS, Android and iOS
(64-bit), with the native library included. The package version starts with the miniaudio version it contains
(`0.11.25.x` = miniaudio 0.11.25).

- One assembly for all platforms. Structs whose layout differs between platforms (`MaDevice`, `MaContext`, ...) are
  opaque; their size and field offsets come from a layout catalog in the native library.
- No DllImport and no marshalling: every function is a `delegate* unmanaged` pointer, resolved once.
- PascalCase names (`ma_engine_init` → `Ma.EngineInit`), overloads with `string`, `in`/`out`/`ref`, `Span<T>` and
  flags enums, `MaBool32` with implicit `bool` conversion, `MaUserData` for callbacks.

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
config.playback.format = MaFormat.F32;
config.dataCallback = &OnData;
using var userData = new MaUserData<State>(state);        // dispose after DeviceUninit
config.pUserData = userData;
DeviceInit(null, in config, device).ThrowIfFailed();
DeviceStart(device).ThrowIfFailed();

[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
static void OnData(MaDevice* pDevice, void* pOutput, void* pInput, uint frameCount)
{
    var state = MaUserData<State>.FromNativePointer(pDevice->pUserData);   // no allocation on the audio thread
    // write frameCount frames to pOutput
}
```

## Notes

- Use opaque structs only through pointers (`MaDevice.Alloc()`/`Free()`), never by value.
- Strings: the `string` overloads use the UTF-16 `..._w` functions on Windows, so non-ASCII paths work there too.
- iOS: the package adds `xanadu-miniaudio.xcframework` to iOS apps automatically.
- The native library must be xanadu-miniaudio from this package; a build of plain miniaudio has no layout catalog.

## Documentation

Source, issues and documentation: [github.com/auritus/xanadu-miniaudio](https://github.com/auritus/xanadu-miniaudio).
The [generator](https://github.com/auritus/xanadu-miniaudio/blob/main/docs/generator.md) explains the C# names and
the overloads, the [layout catalog](https://github.com/auritus/xanadu-miniaudio/blob/main/docs/layout-catalog.md) the
opaque structs.

## License

MIT. miniaudio itself is public domain or MIT No Attribution, see THIRD-PARTY-NOTICES.md.
