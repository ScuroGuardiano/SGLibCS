// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC;

public static unsafe partial class LibC
{
    /// <summary>Linux 2.6.13+.</summary>
    public static int ioprio_get(int which, int who)
        => (int)syscall(SYS_ioprio_get, which, who);
    /// <summary>Linux 2.6.13+.</summary>
    public static int ioprio_set(int which, int who, int ioprio)
        => (int)syscall(SYS_ioprio_set, which, who, ioprio);
}
