// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

using System;
using System.Runtime.InteropServices;

namespace Xanadu.Audio.Miniaudio.Bindings;

/// <summary>
/// Passes a managed object through miniaudio's <c>void* pUserData</c> (device, data source and node callbacks).
/// </summary>
/// <remarks>
/// <code>
/// using var userData = new MaUserData&lt;State&gt;(state);
/// config.pUserData = userData;                                                 // before DeviceInit
/// var state = MaUserData&lt;State&gt;.FromNativePointer(pDevice->pUserData);   // in the [UnmanagedCallersOnly] callback
/// </code>
/// The handle keeps the object alive until <see cref="Dispose"/>; dispose only after the native object is
/// uninitialized. <see cref="FromNativePointer"/> does not allocate and is safe to call on the audio thread.
/// </remarks>
public unsafe sealed class MaUserData<T>(T state) : IDisposable where T : class
{
    /// <summary>
    /// Gets the managed object that the handle refers to.
    /// </summary>
    public T State { get; } = state;

    /// <summary>
    /// Gets the object behind a <c>pUserData</c> pointer that was created from a <see cref="MaUserData{T}"/>.
    /// </summary>
    /// <param name="userData">The <c>pUserData</c> pointer that miniaudio passes to the callback.</param>
    /// <returns>The managed object.</returns>
    /// <remarks>
    /// The pointer must come from a <see cref="MaUserData{T}"/> of the same <typeparamref name="T"/> that is not disposed.
    /// </remarks>
    public static T FromNativePointer(void* userData)
    {
        var handle = GCHandle<T>.FromIntPtr((nint)userData);

        return handle.Target;
    }

    /// <summary>
    /// Gets the handle as a native pointer for <c>pUserData</c>.
    /// </summary>
    /// <returns>
    /// The handle value, or 0 after <see cref="Dispose"/>. <see cref="FromNativePointer(void*)"/> returns the object
    /// for it.
    /// </returns>
    /// <remarks>
    /// The value identifies the handle, not the object's address. The object is not pinned; the garbage collector may
    /// move it, and the value stays valid.
    /// </remarks>
    public nint ToNativePointer() => GCHandle<T>.ToIntPtr(_handle);

    /// <summary>
    /// Converts the handle to a <c>pUserData</c> pointer.
    /// </summary>
    /// <param name="userData">The handle.</param>
    public static implicit operator void*(MaUserData<T> userData) => (void*)userData.ToNativePointer();

    /// <summary>
    /// Converts the handle to a <c>pUserData</c> address.
    /// </summary>
    /// <param name="userData">The handle.</param>
    public static implicit operator nint(MaUserData<T> userData) => userData.ToNativePointer();

    #region IDisposable
    /// <summary>
    /// Releases the handle, so the object can be collected. Calling it again has no effect.
    /// </summary>
    public void Dispose()
    {
        _handle.Dispose();
    }
    #endregion

    #region Implementation
    private GCHandle<T> _handle = new GCHandle<T>(state);
    #endregion
}
