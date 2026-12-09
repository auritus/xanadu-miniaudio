// --------------------------------------------------------------------------------
// Xanadu.NET
//
// MIT License (see LICENSE file for details)
// --------------------------------------------------------------------------------

namespace Xanadu.Audio.Miniaudio.Bindings;

public static partial class Ma
{
    /// <summary>
    /// <c>#define MA_BACKEND_COUNT (ma_backend_null+1)</c>: capacity for <c>GetEnabledBackends</c>.
    /// </summary>
    public const int MA_BACKEND_COUNT = (int)MaBackend.Null + 1;

    /// <summary>
    /// <c>#define MA_JOB_TYPE_RESOURCE_MANAGER_QUEUE_FLAG_NON_BLOCKING MA_JOB_QUEUE_FLAG_NON_BLOCKING</c>.
    /// </summary>
    public const int MA_JOB_TYPE_RESOURCE_MANAGER_QUEUE_FLAG_NON_BLOCKING = (int)MaJobQueueFlags.NonBlocking;
}
