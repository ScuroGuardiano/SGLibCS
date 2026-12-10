// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public struct syscall_arg
{
    private ssize_t __value;
    internal ssize_t Value => __value;

    private unsafe syscall_arg(size_t value) => __value = *(ssize_t*)&value;
    private syscall_arg(ssize_t value) => __value = value;

    public static implicit operator syscall_arg(size_t arg) => new syscall_arg(arg);
    public static implicit operator syscall_arg(ssize_t arg) => new syscall_arg(arg);
    public static implicit operator syscall_arg(long_t arg) => new syscall_arg(arg.Value);

    public static implicit operator syscall_arg(uint arg) => new syscall_arg(new size_t(arg));
    public static implicit operator syscall_arg(int arg) => new syscall_arg(new ssize_t(arg));

    public unsafe static implicit operator syscall_arg(void* arg) => new syscall_arg(new size_t(arg));

    public static implicit operator ssize_t(syscall_arg arg) => arg.Value;
    public static explicit operator int(syscall_arg arg) => (int)arg.Value;

    public override string ToString() => Value.ToString();
}

public struct long_t : IEquatable<long_t>
{
    internal ssize_t __value;
    internal ssize_t Value => __value;

    private long_t(ssize_t value) => __value = value;

    public static implicit operator long(long_t arg) => arg.Value;
    public static explicit operator int(long_t arg) => (int)arg.Value;

    public static explicit operator long_t(long arg) => new long_t(new ssize_t(arg));
    public static implicit operator long_t(int arg) => new long_t(arg);

    public override string ToString() => Value.ToString();

    public override int GetHashCode() => Value.GetHashCode();

    public override bool Equals(object? obj)
    {
        if (obj != null && obj is long_t v)
        {
            return this == v;
        }
        else
        {
            return false;
        }
    }

    public bool Equals(long_t v) => this == v;

    public static long_t operator +(long_t v) => new long_t(v.Value);
    public static long_t operator -(long_t v) => new long_t(-v.Value);
    public static long_t operator ~(long_t v) => new long_t(~v.Value);
    public static long_t operator ++(long_t v) => new long_t(v.Value + 1);
    public static long_t operator --(long_t v) => new long_t(v.Value - 1);
    public static long_t operator +(long_t v1, long_t v2) => new long_t(v1.Value + v2.Value);
    public static long_t operator -(long_t v1, long_t v2) => new long_t(v1.Value - v2.Value);
    public static long_t operator *(long_t v1, long_t v2) => new long_t(v1.Value * v2.Value);
    public static long_t operator /(long_t v1, long_t v2) => new long_t(v1.Value / v2.Value);
    public static long_t operator %(long_t v1, long_t v2) => new long_t(v1.Value % v2.Value);
    public static long_t operator &(long_t v1, long_t v2) => new long_t(v1.Value & v2.Value);
    public static long_t operator |(long_t v1, long_t v2) => new long_t(v1.Value | v2.Value);
    public static long_t operator ^(long_t v1, long_t v2) => new long_t(v1.Value ^ v2.Value);
    public static long_t operator <<(long_t v, int i) => new long_t(v.Value << i);
    public static long_t operator >>(long_t v, int i) => new long_t(v.Value >> i);
    public static bool operator ==(long_t v1, long_t v2) => v1.Value == v2.Value;
    public static bool operator !=(long_t v1, long_t v2) => v1.Value != v2.Value;
    public static bool operator <(long_t v1, long_t v2) => v1.Value < v2.Value;
    public static bool operator >(long_t v1, long_t v2) => v1.Value > v2.Value;
    public static bool operator <=(long_t v1, long_t v2) => v1.Value <= v2.Value;
    public static bool operator >=(long_t v1, long_t v2) => v1.Value >= v2.Value;
}

public struct ulong_t : IEquatable<ulong_t>
{
    internal size_t __value;
    internal size_t Value => __value;

    private ulong_t(size_t value) => __value = value;

    public static implicit operator ulong(ulong_t arg) => arg.Value;
    public static explicit operator uint(ulong_t arg) => (uint)arg.Value;

    public static explicit operator ulong_t(ulong arg) => new ulong_t(new size_t(arg));
    public static implicit operator ulong_t(uint arg) => new ulong_t(arg);

    public override string ToString() => Value.ToString();

    public override int GetHashCode() => Value.GetHashCode();

    public override bool Equals(object? obj)
    {
        if (obj != null && obj is ulong_t v)
        {
            return this == v;
        }
        else
        {
            return false;
        }
    }

    public bool Equals(ulong_t v) => this == v;

    public static ulong_t operator +(ulong_t v) => new ulong_t(v.Value);
    public static ulong_t operator ~(ulong_t v) => new ulong_t(~v.Value);
    public static ulong_t operator ++(ulong_t v) => new ulong_t(v.Value + 1);
    public static ulong_t operator --(ulong_t v) => new ulong_t(v.Value - 1);
    public static ulong_t operator +(ulong_t v1, ulong_t v2) => new ulong_t(v1.Value + v2.Value);
    public static ulong_t operator -(ulong_t v1, ulong_t v2) => new ulong_t(v1.Value - v2.Value);
    public static ulong_t operator *(ulong_t v1, ulong_t v2) => new ulong_t(v1.Value * v2.Value);
    public static ulong_t operator /(ulong_t v1, ulong_t v2) => new ulong_t(v1.Value / v2.Value);
    public static ulong_t operator %(ulong_t v1, ulong_t v2) => new ulong_t(v1.Value % v2.Value);
    public static ulong_t operator &(ulong_t v1, ulong_t v2) => new ulong_t(v1.Value & v2.Value);
    public static ulong_t operator |(ulong_t v1, ulong_t v2) => new ulong_t(v1.Value | v2.Value);
    public static ulong_t operator ^(ulong_t v1, ulong_t v2) => new ulong_t(v1.Value ^ v2.Value);
    public static ulong_t operator <<(ulong_t v, int i) => new ulong_t(v.Value << i);
    public static ulong_t operator >>(ulong_t v, int i) => new ulong_t(v.Value >> i);
    public static bool operator ==(ulong_t v1, ulong_t v2) => v1.Value == v2.Value;
    public static bool operator !=(ulong_t v1, ulong_t v2) => v1.Value != v2.Value;
    public static bool operator <(ulong_t v1, ulong_t v2) => v1.Value < v2.Value;
    public static bool operator >(ulong_t v1, ulong_t v2) => v1.Value > v2.Value;
    public static bool operator <=(ulong_t v1, ulong_t v2) => v1.Value <= v2.Value;
    public static bool operator >=(ulong_t v1, ulong_t v2) => v1.Value >= v2.Value;
}

public static unsafe partial class LibC
{
    public static int STDIN_FILENO => 0;
    public static int STDOUT_FILENO => 1;
    public static int STDERR_FILENO => 2;

    public static int SEEK_SET => 0;
    public static int SEEK_CUR => 1;
    public static int SEEK_END => 2;

    [LibraryImport(libc, SetLastError = true)]
    public static partial int pipe(int* pipefd);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int pipe2(int* pipefd, int flags);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int close(int fd);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int dup(int oldfd);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int dup2(int oldfd, int newfd);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int dup3(int oldfd, int newfd, int flags);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int fsync(int fd);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int fdatasync(int fd);

    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t read(int fd, void* buf, size_t count);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t write(int fd, void* buf, size_t count);

    [LibraryImport(libc, SetLastError = true)]
    public static partial int chown(byte* path, uid_t owner, gid_t group);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int fchown(int fd, uid_t owner, gid_t group);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int lchown(byte* path, uid_t owner, gid_t group);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int fchownat(int dirfd, byte* path, uid_t owner, gid_t group, int flags);

    [LibraryImport(libc, SetLastError = true)]
    public static partial int link(byte* oldpath, byte* newpath);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int linkat(int olddirfd, byte* oldpath, int newdirfd, byte* newpath, int flags);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int symlink(byte* target, byte* linkpath);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int symlinkat(byte* target, int newdirfd, byte* linkpath);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t readlink(byte* pathname, byte* buf, size_t bufsize);
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t readlinkat(int dirfd, byte* pathname, byte* buf, size_t bufsize);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int unlink(byte* pathname);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int unlinkat(int dirfd, byte* pathname, int flags);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int rmdir(byte* pathname);

    public static int F_OK => 0;
    public static int R_OK => 4;
    public static int W_OK => 2;
    public static int X_OK => 1;

    [LibraryImport(libc, SetLastError = true)]
    public static partial int access(byte* pathname, int mode);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int faccessat(int dirfd, byte* pathname, int mode, int flags);

    [LibraryImport(libc, SetLastError = true)]
    public static partial int chdir(byte* path);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int fchdir(int fd);
    [LibraryImport(libc, SetLastError = true)]
    public static partial byte* getcwd(byte* buf, size_t size);

    [LibraryImport(libc)]
    public static partial uint alarm(uint seconds);
    [LibraryImport(libc)]
    public static partial uint sleep(uint seconds);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int pause();


    [LibraryImport(libc, SetLastError = true)]
    public static partial int execve(byte* filename, byte** arg, byte** env);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int fexecve(int fd, byte** arg, byte** env);

    [LibraryImport(libc)]
    public static partial void _exit(int status);

    [LibraryImport(libc)]
    public static partial pid_t getpid();
    [LibraryImport(libc)]
    public static partial pid_t getppid();
    [LibraryImport(libc)]
    public static partial pid_t getpgrp();
    [LibraryImport(libc, SetLastError = true)]
    public static partial pid_t getpgid(pid_t pid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int setpgid(pid_t pid, pid_t pgid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial pid_t setsid();
    [LibraryImport(libc, SetLastError = true)]
    public static partial pid_t getsid(pid_t pid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial byte* ttyname(int fd);
    [LibraryImport(libc)]
    public static partial int ttyname_r(int fd, byte* but, size_t buflen);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int isatty(int fd);
    [LibraryImport(libc, SetLastError = true)]
    public static partial pid_t tcgetpgrp(int fd);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int tcsetpgrp(int fd, pid_t pgrp);

    [LibraryImport(libc)]
    public static partial uid_t getuid();
    [LibraryImport(libc)]
    public static partial uid_t geteuid();
    [LibraryImport(libc)]
    public static partial gid_t getgid();
    [LibraryImport(libc)]
    public static partial gid_t getegid();
    [LibraryImport(libc, SetLastError = true)]
    public static partial int getgroups(int size, gid_t* list);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int setuid(uid_t uid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int seteuid(uid_t uid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int setgid(gid_t gid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int setegid(gid_t gid);

    [LibraryImport(libc, SetLastError = true)]
    public static partial byte* getlogin();
    [LibraryImport(libc)]
    public static partial int getlogin_r(byte* buf, size_t bufsize);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int gethostname(byte* name, size_t len);

    [LibraryImport(libc, SetLastError = true)]
    public static partial long_t pathconf(byte* path, int name);
    [LibraryImport(libc, SetLastError = true)]
    public static partial long_t fpathconf(int fd, int name);

    public static int _SC_ARG_MAX => 0;
    public static int _SC_CHILD_MAX => 1;
    public static int _SC_HOST_NAME_MAX => 180;
    public static int _SC_LOGIN_NAME_MAX => 71;
    public static int _SC_NGROUPS_MAX => 3;
    public static int _SC_CLK_TCK => 2;
    public static int _SC_OPEN_MAX => 4;
    public static int _SC_PAGESIZE => 30;
    public static int _SC_PAGE_SIZE => 30;
    public static int _SC_RE_DUP_MAX => 44;
    public static int _SC_STREAM_MAX => 5;
    public static int _SC_SYMLOOP_MAX => 173;
    public static int _SC_TTY_NAME_MAX => 72;
    public static int _SC_TZNAME_MAX => 6;
    public static int _SC_VERSION => 29;
    public static int _SC_BC_BASE_MAX => 36;
    public static int _SC_BC_DIM_MAX => 37;
    public static int _SC_BC_SCALE_MAX => 38;
    public static int _SC_BC_STRING_MAX => 39;
    public static int _SC_COLL_WEIGHTS_MAX => 40;
    public static int _SC_EXPR_NEST_MAX => 42;
    public static int _SC_LINE_MAX => 43;
    public static int _SC_2_VERSION => 46;
    public static int _SC_2_C_DEV => 48;
    public static int _SC_2_FORT_DEV => 49;
    public static int _SC_2_FORT_RUN => 50;
    public static int _SC_2_LOCALEDEF => 52;
    public static int _SC_2_SW_DEV => 51;
    public static int _SC_PHYS_PAGES => 85;
    public static int _SC_AVPHYS_PAGES => 86;
    public static int _SC_NPROCESSORS_CONF => 83;
    public static int _SC_NPROCESSORS_ONLN => 84;
    public static int _SC_AIO_LISTIO_MAX => 23;
    public static int _SC_AIO_MAX => 24;
    public static int _SC_AIO_PRIO_DELTA_MAX => 25;
    public static int _SC_DELAYTIMER_MAX => 26;
    public static int _SC_MQ_OPEN_MAX => 27;
    public static int _SC_MQ_PRIO_MAX => 28;
    public static int _SC_RTSIG_MAX => 31;
    public static int _SC_SEM_NSEMS_MAX => 32;
    public static int _SC_SEM_VALUE_MAX => 33;
    public static int _SC_SIGQUEUE_MAX => 34;
    public static int _SC_TIMER_MAX => 35;
    public static int _SC_ASYNCHRONOUS_IO => 12;
    public static int _SC_FSYNC => 15;
    public static int _SC_JOB_CONTROL => 7;
    public static int _SC_MAPPED_FILES => 16;
    public static int _SC_MEMLOCK => 17;
    public static int _SC_MEMLOCK_RANGE => 18;
    public static int _SC_MEMORY_PROTECTION => 19;
    public static int _SC_MESSAGE_PASSING => 20;
    public static int _SC_PRIORITIZED_IO => 13;
    public static int _SC_REALTIME_SIGNALS => 9;
    public static int _SC_SAVED_IDS => 8;
    public static int _SC_SEMAPHORES => 21;
    public static int _SC_SHARED_MEMORY_OBJECTS => 22;
    public static int _SC_SYNCHRONIZED_IO => 14;
    public static int _SC_TIMERS => 11;
    public static int _SC_GETGR_R_SIZE_MAX => 69;
    public static int _SC_GETPW_R_SIZE_MAX => 70;
    public static int _SC_THREAD_DESTRUCTOR_ITERATIONS => 73;
    public static int _SC_THREAD_KEYS_MAX => 74;
    public static int _SC_THREAD_STACK_MIN => 75;
    public static int _SC_THREAD_THREADS_MAX => 76;
    public static int _SC_THREADS => 67;
    public static int _SC_THREAD_ATTR_STACKADDR => 77;
    public static int _SC_THREAD_ATTR_STACKSIZE => 78;
    public static int _SC_THREAD_PRIORITY_SCHEDULING => 79;
    public static int _SC_THREAD_PRIO_INHERIT => 80;
    public static int _SC_THREAD_PROCESS_SHARED => 82;
    public static int _SC_THREAD_SAFE_FUNCTIONS => 68;

    [LibraryImport(libc, SetLastError = true)]
    public static partial long_t sysconf(int name);

    [LibraryImport(libc, SetLastError = true)]
    public static partial size_t confstr(int name, byte* buf, size_t len);

    public static int F_ULOCK => 0;
    public static int F_LOCK => 1;
    public static int F_TLOCK => 2;
    public static int F_TEST => 3;

    [LibraryImport(libc, SetLastError = true)]
    public static partial int setreuid(uid_t ruid, uid_t euid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int setregid(gid_t rgid, gid_t egid);
    [LibraryImport(libc)]
    public static partial long_t gethostid();
    [LibraryImport(libc, SetLastError = true)]
    public static partial int nice(int inc);
    [LibraryImport(libc, SetLastError = true)]
    public static partial void sync();
    [LibraryImport(libc, SetLastError = true)]
    public static partial pid_t setpgrp();
    [LibraryImport(libc, SetLastError = true)]
    public static partial int usleep(uint usec);
    [LibraryImport(libc)]
    public static partial uint ualarm(uint usec, uint interval);

    public static int L_SET => 0;
    public static int L_INCR => 1;
    public static int L_XTND => 2;

    [LibraryImport(libc, SetLastError = true)]
    public static partial int brk(void* addr);
    [LibraryImport(libc, SetLastError = true)]
    public static partial void* sbrk(ssize_t increment);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int vhangup();
    [LibraryImport(libc, SetLastError = true)]
    public static partial int chroot(byte* path);
    [LibraryImport(libc)]
    public static partial int getpagesize();
    [LibraryImport(libc, SetLastError = true)]
    public static partial int getdtablesize();
    [LibraryImport(libc, SetLastError = true)]
    public static partial int sethostname(byte* name, size_t len);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int getdomainname(byte* name, size_t len);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int setdomainname(byte* name, size_t len);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int acct(byte* filename);

    [LibraryImport(libc, SetLastError = true)]
    public static partial int setresuid(uid_t ruid, uid_t euid, uid_t suid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int setresgid(gid_t rgid, gid_t egid, gid_t sgid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int getresuid(uid_t* ruid, uid_t* euid, uid_t* suid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int getresgid(gid_t* rgid, gid_t* egid, gid_t* sgid);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int syncfs(int fd);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int euidaccess(byte* pathname, int mode);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int eaccess(byte* pathname, int mode);

    [LibraryImport(libc, SetLastError = true)]
    public static partial syscall_arg syscall(syscall_arg number);
    [LibraryImport(libc, SetLastError = true)]
    public static partial syscall_arg syscall(syscall_arg number, syscall_arg arg1);
    [LibraryImport(libc, SetLastError = true)]
    public static partial syscall_arg syscall(syscall_arg number, syscall_arg arg1, syscall_arg arg2);
    [LibraryImport(libc, SetLastError = true)]
    public static partial syscall_arg syscall(syscall_arg number, syscall_arg arg1, syscall_arg arg2, syscall_arg arg3);
    [LibraryImport(libc, SetLastError = true)]
    public static partial syscall_arg syscall(syscall_arg number, syscall_arg arg1, syscall_arg arg2, syscall_arg arg3, syscall_arg arg4);
    [LibraryImport(libc, SetLastError = true)]
    public static partial syscall_arg syscall(syscall_arg number, syscall_arg arg1, syscall_arg arg2, syscall_arg arg3, syscall_arg arg4, syscall_arg arg5);
    [LibraryImport(libc, SetLastError = true)]
    public static partial syscall_arg syscall(syscall_arg number, syscall_arg arg1, syscall_arg arg2, syscall_arg arg3, syscall_arg arg4, syscall_arg arg5, syscall_arg arg6);
    [LibraryImport(libc, SetLastError = true)]
    public static partial syscall_arg syscall(syscall_arg number, syscall_arg arg1, syscall_arg arg2, syscall_arg arg3, syscall_arg arg4, syscall_arg arg5, syscall_arg arg6, syscall_arg arg7);

    // Raw syscalls.

    /// <summary>The kernel thread ID of the calling thread.</summary>
    public static pid_t gettid() => (int)syscall(SYS_gettid);
    /// <summary>Linux 5.9+. <c>CLOSE_RANGE_CLOEXEC</c> needs Linux 5.11+.</summary>
    public static int close_range(uint first, uint last, uint flags)
        => (int)syscall(SYS_close_range, first, last, flags);
    /// <summary>Linux 5.8+. Unlike glibc's faccessat on older versions, the flags are checked by the kernel.</summary>
    public static int faccessat2(int dirfd, byte* pathname, int mode, int flags)
        => (int)syscall(SYS_faccessat2, dirfd, pathname, mode, flags);

    // loff_t: 64-bit on every platform
    [LibraryImport(libc, SetLastError = true)]
    public static partial ssize_t copy_file_range(int fd_in, long* off_in, int fd_out, long* off_out, size_t len, uint flags);
}
