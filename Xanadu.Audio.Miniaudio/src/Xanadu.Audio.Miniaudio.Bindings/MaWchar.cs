// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

namespace Xanadu.Audio.Miniaudio.Bindings;

/// <summary>
/// C <c>wchar_t</c>, remapped in miniaudio.rsp: UTF-16 code unit on Windows, UTF-32 elsewhere.
/// Only used through pointers (the <c>...W</c> functions); on Windows a pinned <c>char*</c> can be cast to <c>MaWchar*</c>.
/// </summary>
public struct MaWchar;
