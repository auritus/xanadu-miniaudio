// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

namespace Xanadu.Audio.Miniaudio.Generator.Model;

/// <summary>
/// Represents a struct whose layout differs between platforms. The bindings declare it without fields and read its
/// size, alignment and field offsets from the native library.
/// </summary>
/// <param name="TypeName">The C name of the struct.</param>
/// <param name="MemberNames">The fields that the catalog lists, in declaration order.</param>
internal sealed record OpaqueType(
    CName TypeName,
    CName[] MemberNames);
