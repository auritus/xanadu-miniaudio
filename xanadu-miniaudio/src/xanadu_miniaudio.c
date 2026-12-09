
/**
 * xanadu-miniaudio: miniaudio (externals/miniaudio, unchanged) plus a layout catalog
 * to determine the size of a struct at runtime.
 *
 * The catalog lists the results of sizeof, _Alignof and offsetof of miniaudio's public
 * structs, as compiled for this platform, by name:
 *  ("sizeof(ma_device)", "offsetof(ma_device, pUserData)").
 * 
 * Bindings for other languages read it to handle structs whose layout differs between
 * platforms. generated/xma_catalog.c is written by Xanadu.Audio.Miniaudio.Generator (command "catalog").
 *
 * Build with MA_DLL so that every MA_API function is exported. Other miniaudio options (MA_NO_*,
 * MA_ENABLE_*) may be added in CMakeLists.txt; regenerate the catalog afterwards.
 */

#define MINIAUDIO_IMPLEMENTATION
#include "miniaudio.h"

#include <stddef.h>

/**
 * One catalog entry: a C expression's text and its value on this platform.
 */
typedef struct
{
    const char* name;
    size_t value;
} xma_catalog_entry;

#define XMA_API MA_API

#include "generated/xma_catalog.c"
