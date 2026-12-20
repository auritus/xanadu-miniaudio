# The generator

`Xanadu.Audio.Miniaudio.Generator` turns `externals/miniaudio/miniaudio.h` into the layout
catalog of the native library and the C# bindings. It drives
[ClangSharpPInvokeGenerator](https://github.com/dotnet/ClangSharp) (a local .NET tool, `.config/dotnet-tools.json`) and
post-processes its output with Roslyn.

Run it only after changing miniaudio, the generator or one of its input files. The generated files are checked in, and
CI fails if they are not current.

## Running it

```powershell
dotnet run build.cs -- generate                  # catalog, then bindings
dotnet run build.cs -- generate catalog          # only the catalog; build the native library again afterwards
dotnet run build.cs -- generate bindings         # only the C# bindings, from the existing catalog
dotnet run build.cs -- generate bindings --namespace My.Company.Audio --output path/to/folder
```

| Option | Effect |
| --- | --- |
| `--namespace` | C# namespace of all generated types (default `Xanadu.Audio.Miniaudio.Bindings`) |
| `--output` | Folder for the generated bindings (default `Generated/` of the bindings project) |

Ctrl + C stops the running ClangSharp process. Errors are reported as one message, without a stack trace.

## Command `catalog`

Decides which structs can be bound once for all platforms (see [The layout catalog](layout-catalog.md)).

1. ClangSharp runs once per target: Windows, Linux, macOS and Android on x64 and arm64, iOS device and simulator
   (11 runs, `--target=<triple>`). The primary target `x86_64-pc-windows-msvc` runs first.
2. `LayoutBuilder` compares the structs of all runs by a layout signature (field order, sizes, pointers, fixed buffers,
   explicit layouts). Structs that differ, are missing on a target, or embed such a struct by value are
   platform-specific. Enums with different values and differing function signatures are errors.
3. The catalog is written to `xanadu-miniaudio/generated/`:
   - `xma_catalog.c`: compiled into the native library, which exports it as `xma_get_catalog`.
   - `xma_catalog.json`: the input of the command `bindings` (opaque structs, their listed fields, all entries).

## Command `bindings`

Writes the C# API from `xma_catalog.json`.

1. **Names**: ClangSharp runs for the primary target without renames. `NamingService` derives the C# names (see
   [Names](#names)) and writes them to a response file (`--remap`), together with `[Flags]` for the `ma_*_flags` enums.
2. **Declarations**: ClangSharp runs again with the renames. Portable structs, enums and helper types are copied
   unchanged.
3. **Opaque structs** (`OpaqueStructWriter`): structs without fields, with `SizeOf`, `AlignOf`, `Alloc()`, `Free()`
   and a property per listed field. Structs that do not exist on every platform get an empty declaration
   (`UnavailableStructWriter`).
4. **Portable structs** (`PortableStructsWriter`): `PortableStructs.cs` adds the same `SizeOf`, `AlignOf`, `Alloc()`
   and `Free()` to every portable struct, so all structs are allocated the same way. `SizeOf` is the managed `sizeof`;
   `AlignOf` comes from the catalog. `MaLayout.cs` (`LayoutClassWriter`) reads all catalog values the structs need.
5. **Function table**: ClangSharp's DllImports become `static readonly delegate* unmanaged[Cdecl]` fields
   (`Ma.Functions.cs`, `FunctionTableWriter`), resolved from the library that `MaLibrary` loads, and public wrappers
   with parameter names and `NativeTypeName` attributes (`Ma.cs`, `MethodClassWriter`). After tiering, the JIT calls
   each entry point like a constant address. All signatures are blittable (`[assembly: DisableRuntimeMarshalling]`).
6. **Overloads** (`OverloadWriter`): `Ma.Overloads.cs` from the table `overloads.txt`.
7. **Test data** (`TestDataWriter`): `LayoutData.cs` in the test project, with the managed `sizeof` and `offsetof` of
   every portable struct, compared with the native catalog by `PortableStructsMatchNativeCatalog`.
8. **Version** (`VersionPropsWriter`): `Directory.Build.props` of the bindings project gets `MiniaudioVersion` from
   `miniaudio.h`.

Each file comes from one writer that implements `IFileGenerator`; `IGeneratedFileContext` provides the header, the
namespace and the file writer.

Every generated file starts with the auto-generated marker from `templates/generated-header.txt` and uses LF line
endings on every OS. Before writing, only files with the marker are deleted, so the output folder can also hold
hand-written files.

## Names

C names become PascalCase:

| C | C# |
| --- | --- |
| `ma_version()` | `Ma.Version()` |
| `ma_engine`, `ma_device_config` | `MaEngine`, `MaDeviceConfig` |
| `ma_format_f32`, `MA_SUCCESS`, `MA_SOUND_FLAG_DECODE` | `MaFormat.F32`, `MaResult.Success`, `MaSoundFlags.Decode` |
| `ma_standard_sample_rate_48000` | `MaStandardSampleRate.Rate48000` (a name cannot start with a digit) |
| `pUserData`, `playback.channels`, `_pHeap` (struct fields) | `PUserData`, `Playback.Channels`, `PHeap` |

- Functions drop the `Ma` prefix; the class `Ma` already has it.
- Enum members drop the words all members of the enum share.
- All-caps words are lowered (`MA_SUCCESS` to `Success`); mixed case is kept (`IMMNotificationClient`).
- Struct fields, also those of anonymous structs and unions, start with a capital letter. A leading underscore, which
  marks internal fields in miniaudio, is dropped. ClangSharp renames them by qualified name (`ma_device.sampleRate`),
  so function parameters keep their C names (`pConfig`). The catalog keeps the C names
  (`offsetof(ma_device, sampleRate)`).
- Macro constants (`MA_VERSION_MAJOR`) keep their C names.
- `NativeTypeName` attributes show the C types, and each function's summary names the C function.

Two C names that would get the same C# name stop the generator with a list of the conflicts. For fields this includes
the members of the same C# struct: `SizeOf`, `AlignOf`, `Alloc`, `Free`, the struct name and the fields that an
anonymous member promotes into it.

## Input files

All in the generator's project folder.

| File | Content |
| --- | --- |
| `miniaudio.rsp` | ClangSharp settings shared by all runs: input file, defines, type remaps (`wchar_t` to `MaWchar`, `ma_bool32` to `MaBool32`, ...), exclusions, method class `Ma` |
| `overloads.txt` | Hand-maintained table of the overloads, one function per line (see below) |
| `templates/generated-header.txt` | Comment header of every generated C# file, with the auto-generated marker |
| `stubs/` | The few C headers `miniaudio.h` includes; ClangSharp's libclang ships none |

`overloads.txt` lists the parameters that change, by C function:

```text
# <C function> <parameter>=<change> ...
ma_sound_init_from_file pFilePath=string flags=MaSoundFlags
```

| Change | Effect |
| --- | --- |
| `string` | `const char*` becomes `string`; on Windows the call goes to the `..._w` function when it exists |
| `in`, `out`, `ref` | `T*` becomes `in T`, `out T` or `ref T` |
| enum name | `ma_uint32` becomes this flags enum |

Unknown functions, parameters or changes stop the generator. Span overloads are hand-written (`Ma.Spans.cs`).

## Intermediate output

Each ClangSharp run writes to `obj/codegen/<run>/` of the generator project, with its log in `obj/codegen/<run>.log`.
The options of the run (the renames, for example) go to the temporary response file `obj/codegen/<run>.rsp`, which is
deleted after the run. The runs are `catalog-<triple>` (11), `names` and `bindings`. If ClangSharp reports an error,
the generator names the log file.

## Code

| Folder | Content |
| --- | --- |
| `Commands/` | `CatalogCommandHandler` and `BindingsCommandHandler`: the two commands |
| `ClangSharp/` | Running ClangSharp (`ClangSharpService`, options from `ClangSharpArgs`) and reading its output (`ClangSharpOutput`) |
| `LayoutCatalog/` | The layout comparison (`LayoutBuilder`), catalog fields and files, the platform-specific threading types |
| `Writers/` | The generated files: opaque structs, function table, overloads, test data, version |
| `Services/` | Naming, running .NET tools and processes |
| `Model/`, `JsonConverters/`, `Extensions/` | Names, catalog model and its JSON format, small helpers |

`Context` holds all settings and paths. The tests in `Xanadu.Audio.Miniaudio.Generator.Tests` cover naming, the
catalog's JSON format, namespaces, the overload table, the layout comparison and the writers. They build ClangSharp
output from C# source text (`TestOutput`), so they need neither ClangSharp nor the file system.
