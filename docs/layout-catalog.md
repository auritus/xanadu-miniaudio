# The layout catalog

Some miniaudio structs differ between platforms: `ma_mutex` is a `HANDLE` on Windows and a `pthread_mutex_t`
elsewhere, and `ma_device` holds backend-specific unions. C# structs generated for one platform would corrupt memory
on another. A single assembly for all platforms therefore needs to know which structs it can describe in C# and which
it cannot.

## Portable and opaque structs

The [generator](generator.md) compares the structs on 11 targets (Windows, Linux, macOS and Android on x64 and
arm64, iOS device and simulator):

- **Portable structs** (148, e.g. `ma_engine`, `ma_sound`, all configs) are the same everywhere. They are normal C#
  structs and can be used by value or through pointers. Like the opaque structs, they have `SizeOf`, `AlignOf`,
  `Alloc()` and `Free()`; `AlignOf` comes from the catalog.
- **Opaque structs** (12, e.g. `ma_device`, `ma_context`, `ma_log`, the threading types) differ, or embed a struct that
  does. In C# they have no fields. They provide:
  - `SizeOf` and `AlignOf`: the native values on this platform.
  - `Alloc()` and `Free()`: zeroed, aligned native memory for one instance.
  - A `ref` property per field whose type is the same everywhere: `device->pUserData`, `device->playback.channels`.
  - A pointer property per embedded opaque struct: `resourceManager->log`.

Use opaque structs only through pointers, never by value. Backend-specific members (the anonymous unions) have no
properties.

## The catalog

The native library `xanadu-miniaudio` is miniaudio plus the export `xma_get_catalog`. It returns name/value pairs for
`sizeof`, `alignof` and `offsetof` of the catalog's structs, as compiled for its platform:

```text
sizeof(ma_device)
alignof(ma_device)
offsetof(ma_device, pUserData)
```

The catalog lists all portable structs with every field, and the opaque structs with the fields whose types are the
same everywhere. It does not depend on the C# bindings; any language can read it.
`xanadu-miniaudio/generated/xma_catalog.json` records which structs are opaque and which fields are listed.

## At runtime

`MaCatalog` reads the catalog once. `MaLayout` holds the values that the opaque structs use in `static readonly`
fields; after tiering, the JIT treats them as constants, so a property costs the same as a normal field access.
A missing entry fails with its name: the native library was built from another catalog than the bindings.

## Verification

The test `PortableStructsMatchNativeCatalog` compares `sizeof` and every field offset of all portable structs (about
1000 values) with the native catalog, on whatever platform it runs.

## Limits

- 64-bit only: the comparison assumes 8-byte pointers.
- The bindings need `xanadu-miniaudio`; a build of plain miniaudio has no catalog.
