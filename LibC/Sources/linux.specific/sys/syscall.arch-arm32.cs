// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC;

public static partial class LibC
{
    public static int SYS_io_destroy => 244;
    public static int SYS_io_getevents => 245;
    public static int SYS_io_setup => 243;
    public static int SYS_io_submit => 246;
    // Not on this architecture. The number is unassigned here, so the kernel answers ENOSYS
    // (scripts/syscalltbl.sh fills the gaps of the table with sys_ni_syscall).
    public static int SYS_memfd_secret => 447;
}
