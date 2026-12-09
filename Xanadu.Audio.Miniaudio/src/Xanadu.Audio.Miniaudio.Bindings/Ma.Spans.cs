// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Runtime.CompilerServices;

namespace Xanadu.Audio.Miniaudio.Bindings;

public static unsafe partial class Ma
{
    /// <summary>
    /// Calls <c>ma_context_init</c>.
    /// </summary>
    public static MaResult ContextInit(ReadOnlySpan<MaBackend> backends, in MaContextConfig pConfig, MaContext* pContext)
    {
        fixed (MaBackend* __backends = backends)
        fixed (MaContextConfig* __pConfig = &Unsafe.AsRef(in pConfig))
        {
            return ContextInit(__backends, (uint)backends.Length, __pConfig, pContext);
        }
    }

    /// <summary>
    /// Calls <c>ma_get_enabled_backends</c>.
    /// </summary>
    public static MaResult GetEnabledBackends(Span<MaBackend> pBackends, out nuint pBackendCount)
    {
        pBackendCount = default;
        fixed (MaBackend* __pBackends = pBackends)
        fixed (nuint* __pBackendCount = &pBackendCount)
        {
            return GetEnabledBackends(__pBackends, (nuint)pBackends.Length, __pBackendCount);
        }
    }

    /// <summary>
    /// Calls <c>ma_device_get_name</c>.
    /// </summary>
    public static MaResult DeviceGetName(MaDevice* pDevice, MaDeviceType type, Span<byte> pName, out nuint pLengthNotIncludingNullTerminator)
    {
        pLengthNotIncludingNullTerminator = default;
        fixed (byte* __pName = pName)
        fixed (nuint* __pLength = &pLengthNotIncludingNullTerminator)
        {
            return DeviceGetName(pDevice, type, (sbyte*)__pName, (nuint)pName.Length, __pLength);
        }
    }

    /// <summary>
    /// Calls <c>ma_vfs_read</c>.
    /// </summary>
    public static MaResult VfsRead(void* pVFS, void* file, Span<byte> pDst, out nuint pBytesRead)
    {
        pBytesRead = default;
        fixed (byte* __pDst = pDst)
        fixed (nuint* __pBytesRead = &pBytesRead)
        {
            return VfsRead(pVFS, file, __pDst, (nuint)pDst.Length, __pBytesRead);
        }
    }

    /// <summary>
    /// Calls <c>ma_vfs_write</c>.
    /// </summary>
    public static MaResult VfsWrite(void* pVFS, void* file, ReadOnlySpan<byte> pSrc, out nuint pBytesWritten)
    {
        pBytesWritten = default;
        fixed (byte* __pSrc = pSrc)
        fixed (nuint* __pBytesWritten = &pBytesWritten)
        {
            return VfsWrite(pVFS, file, __pSrc, (nuint)pSrc.Length, __pBytesWritten);
        }
    }

    /// <summary>
    /// Calls <c>ma_channel_map_init_standard</c>.
    /// </summary>
    public static void ChannelMapInitStandard(MaStandardChannelMap standardChannelMap, Span<byte> pChannelMap, uint channels)
    {
        fixed (byte* __pChannelMap = pChannelMap)
        {
            ChannelMapInitStandard(standardChannelMap, __pChannelMap, (nuint)pChannelMap.Length, channels);
        }
    }

    /// <summary>
    /// Calls <c>ma_channel_map_is_valid</c>.
    /// </summary>
    public static MaBool32 ChannelMapIsValid(ReadOnlySpan<byte> pChannelMap)
    {
        fixed (byte* __pChannelMap = pChannelMap)
        {
            return ChannelMapIsValid(__pChannelMap, (uint)pChannelMap.Length);
        }
    }

    /// <summary>
    /// Calls <c>ma_channel_map_to_string</c>.
    /// </summary>
    public static nuint ChannelMapToString(ReadOnlySpan<byte> pChannelMap, Span<byte> pBufferOut)
    {
        fixed (byte* __pChannelMap = pChannelMap)
        fixed (byte* __pBufferOut = pBufferOut)
        {
            return ChannelMapToString(__pChannelMap, (uint)pChannelMap.Length, (sbyte*)__pBufferOut, (nuint)pBufferOut.Length);
        }
    }
}
