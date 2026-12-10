// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;

namespace ScuroGuardiano.LibC;

// Layout of glibc's siginfo_t (32-bit): si_signo, si_errno, si_code, then the _sifields union at
// offset 12 (__ARCH_SI_PREAMBLE_SIZE, see include/uapi/asm-generic/siginfo.h).
// Not valid on mips, where si_code and si_errno are swapped.
[StructLayout(LayoutKind.Explicit)]
public unsafe struct siginfo_t
{
    [FieldOffset(0)] private fixed byte __size[128];

    [FieldOffset(0)] public int si_signo;
    [FieldOffset(4)] public int si_errno;
    [FieldOffset(8)] public int si_code;

    // _kill, _rt, _sigchld
    [FieldOffset(12)] public pid_t si_pid;
    [FieldOffset(16)] public uid_t si_uid;
    [FieldOffset(20)] public int si_status;
    [FieldOffset(24)] public clock_t si_utime;
    [FieldOffset(28)] public clock_t si_stime;
    [FieldOffset(20)] public sigval si_value;
    [FieldOffset(20)] public void* si_ptr;
    [FieldOffset(20)] public int si_int;

    // _timer
    [FieldOffset(12)] public int si_timerid;
    [FieldOffset(16)] public int si_overrun;

    // _sigfault
    [FieldOffset(12)] public void* si_addr;
    [FieldOffset(16)] public short si_addr_lsb;
    [FieldOffset(20)] public void* si_lower;
    [FieldOffset(24)] public void* si_upper;
    [FieldOffset(20)] public uint si_pkey;

    // _sigpoll
    [FieldOffset(12)] public long_t si_band;
    [FieldOffset(16)] public int si_fd;

    // _sigsys
    [FieldOffset(12)] public void* si_call_addr;
    [FieldOffset(16)] public int si_syscall;
    [FieldOffset(20)] public uint si_arch;
}

public unsafe struct sigevent_t
{
    public sigval sigev_value;
    public int sigev_signo;
    public int sigev_notify;
    public void* sigev_notify_function;
    public void* sigev_notify_attributes;
    private fixed byte __pad[44];
}
