// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC;

/// <summary>
/// The kernel's 64-bit time <c>timespec</c>, used by the syscalls bound with raw <c>syscall()</c> calls
/// (<see cref="LibC.epoll_pwait2"/>, <see cref="LibC.futex_waitv"/>, ...). Unlike <see cref="timespec"/>,
/// it does not overflow in 2038 on 32-bit platforms.
/// </summary>
public struct __kernel_timespec
{
    public long tv_sec;
    public long tv_nsec;
}
