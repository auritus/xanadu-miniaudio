# Xanadu.Audio.Miniaudio

[![CI](https://github.com/auritus/xanadu-miniaudio/actions/workflows/ci.yml/badge.svg)](https://github.com/auritus/xanadu-miniaudio/actions/workflows/ci.yml)

C# bindings for the [miniaudio](https://miniaud.io) library `v0.11.25`, together with the native library they
need. The goal is to have one NuGet package for Windows, Linux, macOS, Android and iOS (64-bit).

- Complete library API containing every public function, struct and enum, generated from `miniaudio.h` by the
  [generator](docs/generator.md) in this repository.
- Every function is a cached `delegate* unmanaged` pointer.
- C# standard [naming](docs/generator.md#names), convenience overloads with `string`, `in`/`out`/`ref`,
  `Span<T>` and flags enums, `bool` conversions, exceptions on request.

```csharp
using static Xanadu.Audio.Miniaudio.Bindings.Ma;

var engine = MaEngine.Alloc();

EngineInit(null, engine).ThrowIfFailed();
EnginePlaySound(engine, "music.flac", null).ThrowIfFailed();
```

## Using the bindings

`using static Xanadu.Audio.Miniaudio.Bindings.Ma;` imports all functions (`EngineInit`, `DeviceStart`, ...).

### Overloads and conversions

Some **Overloads** next to the raw pointer signatures exist; they only pin and forward:
  - `string` for `const char*`. On Windows they call the UTF-16 `..._w` function.
  - `in`/`out`/`ref T`: `EngineInit(in config, engine)`, `SoundGetLengthInSeconds(sound, out float seconds)`.
  - Flags enums for `ma_uint32 flags`: `MaSoundFlags.Decode | MaSoundFlags.Async`.
  - `Span<T>` where a pointer and a count belong together: `GetEnabledBackends(backends, out count)`.

`MaBool32`/`MaBool8` convert implicitly to and from `bool`.

Callbacks are of type `delegate* unmanaged[Cdecl]`; use methods annotated with `[UnmanagedCallersOnly]`.
`MaUserData<T>` can be used to pass a managed object through `pUserData` without allocating in the callback:

```csharp
using var userData = new MaUserData<State>(state);      // dispose after DeviceUninit

config.pUserData = userData;
config.dataCallback = &OnData;

[UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
static void OnData(MaDevice* pDevice, void* pOutput, void* pInput, uint frameCount)
{
    var state = MaUserData<State>.FromNativePointer(pDevice->pUserData);
}
```

### Native memory

miniaudio keeps pointers into its objects, so they must not move. Every struct allocates zeroed,
aligned native memory with `Alloc()` (`MaEngine.Alloc()`, `MaDevice.Alloc()`) and releases it with `Free()`.

### Error handling

Most functions return `MaResult`. `ThrowIfFailed()` throws a `MaException` with miniaudio's error text.

## Repository

| Path | Content |
| --- | --- |
| `externals/miniaudio/` | miniaudio as Git submodule, unchanged |
| `xanadu-miniaudio/` | CMake project of the native library; `generated/` holds the type information catalog |
| `Xanadu.Audio.Miniaudio/src/Xanadu.Audio.Miniaudio.Bindings/` | The bindings: `Generated/` plus a few hand-written files |
| `Xanadu.Audio.Miniaudio/src/Xanadu.Audio.Miniaudio.Generator/` | The [generator](docs/generator.md) |
| `Xanadu.Audio.Miniaudio/src/Xanadu.Audio.Miniaudio.Sample/` | Sample: a sine via `MaDevice`, or file playback via `MaEngine` |
| `Xanadu.Audio.Miniaudio/tests/` | Tests of the bindings and of the generator |
| `docs/` | [Generator](docs/generator.md), [layout catalog](docs/layout-catalog.md), [CI and releases](docs/ci-and-releases.md) |
| `build.cs` | Build script: `native`, `generate`, `test`, `pack`, `package-test` |

## Build

```powershell
git submodule update --init

dotnet run build.cs -- native        # native library for this machine; --rid for others (win-arm64, linux-arm64, android-arm64, ios, ...)
dotnet run build.cs -- test
dotnet run build.cs -- pack           # NuGet package into artifacts/, with the native libraries in xanadu-miniaudio/bin
dotnet run build.cs -- package-test   # runs a small application against the package in artifacts/
dotnet run --project Xanadu.Audio.Miniaudio/src/Xanadu.Audio.Miniaudio.Sample -- externals/miniaudio/data/16-44100-stereo.flac
```

- **Requirements**: the .NET SDK from `global.json`. `native` also needs CMake and a C compiler: Visual Studio,
  GCC/Clang, Xcode (macOS, iOS) or the Android NDK.
- **Output**: `native` writes `xanadu-miniaudio/bin/runtimes/<rid>/native/`, the NuGet layout, which the bindings
  project packs and copies to its build output. For iOS it writes an xcframework, which the package adds to iOS apps.
- **Targets**: macOS 12.0 (`--macos-min`), iOS 12.2 (`--ios-min`), Android 21 with 16 KB pages. The Windows DLL
  links the C runtime statically.
- **Generated code** is checked in. Regenerate it only after changing miniaudio or the generator:
  `dotnet run build.cs -- generate`, see [the generator](docs/generator.md).

## CI and releases

[CI and releases](docs/ci-and-releases.md) describes the CI jobs, the versions, the one-time setup,
the release steps and updating miniaudio.

## Limits

- 64-bit only.
- The bindings need `xanadu-miniaudio`; a build of plain miniaudio has no catalog.
- Function-like macros are not generated. `MA_BACKEND_COUNT` (`BackendCount`) and one flag alias
  (`JobTypeResourceManagerQueueFlagNonBlocking`) are hand-written (`Ma.Constants.cs`).
- Excluded: `ma_log_postf`/`ma_log_postv` (varargs) and the deprecated `ma_resource_manager_job*` aliases.
- The backend-specific unions of `MaContext` and `MaDevice` have no accessors.

## License

MIT (`LICENSE`). miniaudio is public domain or MIT No Attribution (`THIRD-PARTY-NOTICES.md`).
