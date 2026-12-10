// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

[StructLayout(LayoutKind.Explicit)]
public unsafe struct sigset_t
{
    [FieldOffset(0)]
    private size_t __align;
    [FieldOffset(0)]
    private fixed byte __data[128];
}

[StructLayout(LayoutKind.Explicit)]
public unsafe struct sigval
{
    [FieldOffset(0)]
    public int sival_int;
    [FieldOffset(0)]
    public void* sival_ptr;
}

public unsafe struct stack_t
{
    public void* ss_sp;
    public int ss_flags;
    public size_t ss_size;
}

public unsafe struct sigaction
{
    private void* __handler;
    public void* sa_handler { get => __handler; set => __handler = value; }
    public void* sa_sigaction { get => __handler; set => __handler = value; }
    public sigset_t sa_mask;
    public int sa_flags { get; set; }
    public void* sa_restorer { get; set; }
}

public static unsafe partial class LibC
{
    public static int SIG_BLOCK => 0;
    public static int SIG_UNBLOCK => 1;
    public static int SIG_SETMASK => 2;

    public static int SI_ASYNCNL => (-60);
    public static int SI_TKILL => (-6);
    public static int SI_SIGIO => (-5);
    public static int SI_ASYNCIO => (-4);
    public static int SI_MESGQ => (-3);
    public static int SI_TIMER => (-2);
    public static int SI_QUEUE => (-1);
    public static int SI_USER => 0;
    public static int SI_KERNEL => 128;

    public static void* SIG_HOLD => (void*)2;

    public static int FPE_INTDIV => 1;
    public static int FPE_INTOVF => 2;
    public static int FPE_FLTDIV => 3;
    public static int FPE_FLTOVF => 4;
    public static int FPE_FLTUND => 5;
    public static int FPE_FLTRES => 6;
    public static int FPE_FLTINV => 7;
    public static int FPE_FLTSUB => 8;

    public static int ILL_ILLOPC => 1;
    public static int ILL_ILLOPN => 2;
    public static int ILL_ILLADR => 3;
    public static int ILL_ILLTRP => 4;
    public static int ILL_PRVOPC => 5;
    public static int ILL_PRVREG => 6;
    public static int ILL_COPROC => 7;
    public static int ILL_BADSTK => 8;

    public static int SEGV_MAPERR => 1;
    public static int SEGV_ACCERR => 2;
    public static int SEGV_BNDERR => 3;
    public static int SEGV_PKUERR => 4;

    public static int BUS_ADRALN => 1;
    public static int BUS_ADRERR => 2;
    public static int BUS_OBJERR => 3;
    public static int BUS_MCEERR_AR => 4;
    public static int BUS_MCEERR_AO => 5;

    public static int CLD_EXITED => 1;
    public static int CLD_KILLED => 2;
    public static int CLD_DUMPED => 3;
    public static int CLD_TRAPPED => 4;
    public static int CLD_STOPPED => 5;
    public static int CLD_CONTINUED => 6;

    public static int SIGEV_SIGNAL => 0;
    public static int SIGEV_NONE => 1;
    public static int SIGEV_THREAD => 2;

    public static int SIGRTMIN => _SIGRTMIN();
    public static int SIGRTMAX => _SIGRTMAX();

    [LibraryImport(libc, EntryPoint = "__libc_current_sigrtmin")]
    private static partial int _SIGRTMIN();
    [LibraryImport(libc, EntryPoint = "__libc_current_sigrtmax")]
    private static partial int _SIGRTMAX();

    [LibraryImport(libc, SetLastError = true)]
    public static partial int kill(pid_t pid, int signum);

    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigemptyset(sigset_t* set);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigfillset(sigset_t* set);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigaddset(sigset_t* set, int signum);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigdelset(sigset_t* set, int signum);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigismember(sigset_t* set, int signum);

    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigprocmask(int how, sigset_t* set, sigset_t* oldset);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigsuspend(sigset_t* set);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigaction(int signum, sigaction* act, sigaction* oldact);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigpending(sigset_t* set);
    [LibraryImport(libc)]
    public static partial int sigwait(sigset_t* set, int* sig);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigwaitinfo(sigset_t* set, siginfo_t* info);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigtimedwait(sigset_t* set, siginfo_t* info, timespec* timeout);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigqueue(pid_t pid, int sig, sigval value);

    [LibraryImport(libpthread)]
    public static partial int pthread_sigmask(int how, sigset_t* set, sigset_t* oldset);
    [LibraryImport(libpthread)]
    public static partial int pthread_kill(pthread_t thread, int sig);

    [LibraryImport(libc)]
    public static partial void psiginfo(siginfo_t* info, byte* s);
    [LibraryImport(libc)]
    public static partial void psignal(int sig, byte* s);

    [LibraryImport(libc, SetLastError = true)]
    public static partial int killpg(pid_t pid, int sig);

    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigaltstack(stack_t* ss, stack_t* oldss);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sighold(int sig);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigignore(int sig);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int siginterrupt(int sig, int flag);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigrelse(int sig);

    public static int TRAP_BRKPT => 1;
    public static int TRAP_TRACE => 2;
    public static int TRAP_BRANCH => 3;
    public static int TRAP_HWBKPT => 4;
    public static int POLL_IN => 1;
    public static int POLL_OUT => 2;
    public static int POLL_MSG => 3;
    public static int POLL_ERR => 4;
    public static int POLL_PRI => 5;
    public static int POLL_HUP => 6;
    public static int SS_ONSTACK => 1;
    public static int SS_DISABLE => 2;

    public static int SS_AUTODISARM => unchecked((int)0x80000000);
    public static int SS_FLAG_BITS => SS_AUTODISARM;

    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigisemptyset(sigset_t* set);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigorset(sigset_t* set, sigset_t* set1, sigset_t* set2);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sigandset(sigset_t* set, sigset_t* set1, sigset_t* set2);

    public static int SA_NOMASK => SA_NODEFER;
    public static int SA_ONESHOT => SA_RESETHAND;

    public static void* SIG_ERR => (void*)-1;
    public static void* SIG_DFL => (void*)0;
    public static void* SIG_IGN => (void*)1;

    [LibraryImport(libc, SetLastError = true)]
    public static partial int raise(int sig);

    public static int tgkill(pid_t tgid, pid_t tid, int sig)
        => (int)syscall(SYS_tgkill, (int)tgid, (int)tid, sig);
}
