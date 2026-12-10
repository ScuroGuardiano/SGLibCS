// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC;

public static unsafe partial class LibC
{
    /// <summary>Linux 4.3+.</summary>
    public static int membarrier(int cmd, uint flags, int cpu_id)
        => (int)syscall(SYS_membarrier, cmd, flags, cpu_id);
}
