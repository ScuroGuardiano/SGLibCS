// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Reflection;
using System.Text;

namespace ScuroGuardiano.LibC.Tests;

public class FunctionsTests
{
    // Not P/Invokes of a C function with the same name: macros and inline helpers, and wrappers that
    // call syscall() directly (their numbers are checked by ConstantsTests.SyscallNumbers_MatchTheKernelHeaders,
    // their argument structs by StructTests).
    private static readonly HashSet<string> Unchecked =
    [
        "CMSG_DATA", "CMSG_NXTHDR", "CMSG_FIRSTHDR", "CMSG_LEN", "CMSG_ALIGN", "CMSG_SPACE",
        "htons", "ntohs", "GROUP_FILTER_SIZE", "SO_EE_OFFENDER",
        "CPU_SET_S", "CPU_CLR_S", "CPU_ISSET_S", "CPU_AND_S", "CPU_OR_S", "CPU_XOR_S", "CPU_COUNT_S", "CPU_ZERO_S", "CPU_EQUAL_S",
        "CPU_SET", "CPU_CLR", "CPU_ISSET", "CPU_AND", "CPU_OR", "CPU_XOR", "CPU_COUNT", "CPU_ZERO", "CPU_EQUAL",
        "S_ISDIR", "S_ISCHR", "S_ISBLK", "S_ISREG", "S_ISFIFO", "S_ISLNK", "S_ISSOCK",
        "io_setup", "io_destroy", "io_submit", "io_getevents",
        "io_uring_register", "io_uring_setup", "io_uring_enter",
        "openat2",
        "pidfd_open", "pidfd_send_signal", "pidfd_getfd", "close_range", "faccessat2", "fchmodat2", "epoll_pwait2",
        "process_madvise", "process_mrelease", "mseal", "memfd_secret", "cachestat",
        "fsopen", "fsconfig", "fsmount", "fspick", "move_mount", "open_tree", "open_tree_attr", "mount_setattr",
        "statmount", "listmount", "landlock_create_ruleset", "landlock_add_rule", "landlock_restrict_self",
        "futex_waitv", "futex_wake", "futex_wait", "futex_requeue", "setxattrat", "getxattrat", "listxattrat",
        "removexattrat", "file_getattr", "file_setattr", "gettid", "tgkill", "membarrier", "sched_setattr",
        "sched_getattr", "ioprio_get", "ioprio_set",
    ];

    // The stat family is bound to the glibc symbols that exist in every glibc version. Since glibc 2.33,
    // programs compiled against the headers link to new symbols instead; the old ones stay exported.
    private static readonly Dictionary<string, string> LegacySymbols = new()
    {
        ["__xstat"] = "stat", ["__fxstat"] = "fstat", ["__lxstat"] = "lstat", ["__fxstatat"] = "fstatat",
        ["__xmknod"] = "mknod", ["__xmknodat"] = "mknodat",
        ["__xstat64"] = "stat64", ["__fxstat64"] = "fstat64", ["__lxstat64"] = "lstat64", ["__fxstatat64"] = "fstatat64",
    };

    private static readonly Dictionary<string, nint> Libraries = [];

    [Theory]
    [MemberData(nameof(Data))]
    public void Functions_CallTheCFunctions(CIncludes includes, string[] functions)
    {
        using var program = new CProgram();
        program.Include(includes);
        program.Include("stdint.h");
        program.BeginMain();

        var symbolsUsedByDotnet = new HashSet<string>();
        var index = 0;
        foreach (var functionName in functions)
        {
            if (functionName is "errno" or "SIGRTMIN" or "SIGRTMAX")
            {
                // macros that read a value
                program.AppendLine($"int rv{index++} = {functionName};");
                continue;
            }

            foreach (var method in typeof(LibC).GetMethods(BindingFlags.Static | BindingFlags.Public).Where(m => m.Name == functionName))
            {
                AddCall(method, ref index, program);
                if (Bindings.GetImport(method) is { } import)
                {
                    symbolsUsedByDotnet.Add(import.Symbol);
                }
            }

            // A public function that calls a private P/Invoke uses the name "_{function}".
            foreach (var method in typeof(LibC).GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Where(m => m.Name == $"_{functionName}"))
            {
                if (Bindings.GetImport(method) is { } import)
                {
                    symbolsUsedByDotnet.Add(import.Symbol);
                }
            }
        }

        program.EndMain();

        var nativeUsed = ElfReader.GetUndefinedSymbols(program.Compile());
        var wrongNames = symbolsUsedByDotnet
            .Where(s => !nativeUsed.Contains(s) && !(LegacySymbols.TryGetValue(s, out var current) && nativeUsed.Contains(current)))
            .ToArray();
        Assert.True(wrongNames.Length == 0,
            $"Used  : {string.Join(", ", wrongNames)}\nActual: {string.Join(", ", nativeUsed.Except(symbolsUsedByDotnet))}");
    }

    [Fact]
    public void EveryFunction_IsChecked()
    {
        var properties = typeof(LibC).GetProperties().Select(p => p.GetMethod).ToHashSet();
        var checkedNames = Data.SelectMany(row => row.Data.Item2).ToHashSet();
        var missing = typeof(LibC).GetMethods(BindingFlags.Static | BindingFlags.Public)
            .Where(m => !properties.Contains(m) && !Unchecked.Contains(m.Name) && !checkedNames.Contains(m.Name))
            .Select(m => m.Name)
            .Distinct()
            .ToArray();

        Assert.True(missing.Length == 0, $"Functions missing from FunctionsTests.Data: {string.Join(", ", missing)}");
    }

    [Fact]
    public unsafe void EveryImport_ResolvesInItsLibrary()
    {
        foreach (var method in typeof(LibC).GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic))
        {
            if (Bindings.GetImport(method) is not var (library, symbol))
            {
                continue;
            }

            if (!Libraries.TryGetValue(library, out var handle))
            {
                fixed (byte* fileName = Encoding.UTF8.GetBytes(library + "\0"))
                {
                    handle = (nint)LibC.dlopen(fileName, LibC.RTLD_LAZY);
                }

                Assert.True(handle != 0, $"Library not found: {library}");
                Libraries.Add(library, handle);
            }

            fixed (byte* name = Encoding.UTF8.GetBytes(symbol + "\0"))
            {
                Assert.True(LibC.dlsym((void*)handle, name) is not null, $"Symbol not found in {library}: {symbol}");
            }
        }
    }

    private static void AddCall(MethodInfo method, ref int index, CProgram program)
    {
        string[] arguments = method.Name switch
        {
            "execve" => ["(char*)1", "(char * const*)1", "(char * const*)1"],
            "fexecve" => ["(int)1", "(char * const*)1", "(char * const*)1"],
            _ => method.GetParameters().Select(p => $"({CType.GetName(p.ParameterType)})1").ToArray(),
        };

        var returnType = CType.GetName(method.ReturnType);
        program.AddCall(returnType == "void" ? null : $"{returnType} rv{index++}", method.Name, arguments);
    }

    public static TheoryData<CIncludes, string[]> Data => new()
    {
        { "sys/socket.h",
          [
            "socket",
            "socketpair",
            "shutdown",
            "bind",
            "connect",
            "listen",
            "accept",
            "getsockname",
            "getpeername",
            "send",
            "recv",
            "sendto",
            "recvfrom",
            "sendmsg",
            "recvmsg",
            "getsockopt",
            "setsockopt" ]
        },
        { new CIncludes("sys/socket.h",
                        gnuSource: true),
          [
            "accept4",
            "sendmmsg",
            "recvmmsg" ]
        },
        { "errno.h",
          [
            "errno" ]
        },
        { "string.h",
          [
            "strerror_r" ]
        },
        { "unistd.h",
          [
            "_exit" ] // no return function
        },
        { "unistd.h",
          [
            "syscall",
            "sbrk",
            "getlogin",
            "getcwd",
            "ttyname" ]
        },
        { "grp.h",
          [
            "setgroups",
            "getgrnam_r"
            ]
        },
        { "stdio.h",
          [
            "ctermid"
            ]
        },
        { new CIncludes([ "fcntl.h",
                                "unistd.h" /* missing ssize_t declaration for fcntl.h */ ],
                        GnuSource: true),
          [
            "creat",
            "fcntl",
            "open",
            "openat",
            "posix_fadvise",
            "posix_fallocate",
            "fallocate",
            "name_to_handle_at",
            "open_by_handle_at",
            "readahead",
            "sync_file_range",
            "vmsplice",
            "splice",
            "tee"]
        },
        { new CIncludes("unistd.h",
                        gnuSource: true),
          [
            "pipe",
            "pipe2",
            "close",
            "dup",
            "dup2",
            "dup3",
            "lseek",
            "fsync",
            "fdatasync",
            "read",
            "write",
            "pread",
            "pwrite",
            "chown",
            "fchown",
            "lchown",
            "fchownat",
            "link",
            "linkat",
            "symlink",
            "symlinkat",
            "readlink",
            "readlinkat",
            "unlink",
            "unlinkat",
            "rmdir",
            "truncate",
            "ftruncate",
            "access",
            "faccessat",
            "chdir",
            "fchdir",
            "alarm",
            "sleep",
            "pause",
            "getpid",
            "getppid",
            "getpgrp",
            "getpgid",
            "setpgid",
            "setsid",
            "getsid",
            "ttyname_r",
            "isatty",
            "tcgetpgrp",
            "tcsetpgrp",
            "getuid",
            "geteuid",
            "getgid",
            "getegid",
            "getgroups",
            "setuid",
            "seteuid",
            "setgid",
            "setegid",
            "getlogin_r",
            "gethostname",
            "pathconf",
            "fpathconf",
            "sysconf",
            "confstr",
            "setreuid",
            "setregid",
            "lockf",
            "gethostid",
            "nice",
            "sync",
            "setpgrp",
            "usleep",
            "ualarm",
            "brk",
            "vhangup",
            "chroot",
            "getpagesize",
            "getdtablesize",
            "sethostname",
            "getdomainname",
            "setdomainname",
            "acct",
            "setresuid",
            "setresgid",
            "getresuid",
            "getresgid",
            "syncfs",
            "euidaccess",
            "eaccess",
            "fexecve",
            "execve" ]
        },
        { "sys/epoll.h",
          [
            "epoll_create",
            "epoll_create1",
            "epoll_ctl",
            "epoll_wait",
            "epoll_pwait" ]
        },
        { "sys/ioctl.h",
          [
            "ioctl" ]
        },
        { new CIncludes("sched.h", true),
          [
            "sched_get_priority_max",
            "sched_get_priority_min",
            "sched_rr_get_interval",
            "sched_yield",
            "unshare",
            "setns",
            "sched_getcpu",
            "sched_getaffinity",
            "sched_setaffinity",
            "sched_getscheduler" ]
        },
        { new CIncludes("signal.h", gnuSource: true),
          [
            "SIGRTMIN",
            "SIGRTMAX",
            "sigpause",
            "sigrelse",
            "sigisemptyset",
            "sigorset",
            "sigandset",
            "raise",
            "kill",
            "sigemptyset",
            "sigfillset",
            "sigaddset",
            "sigdelset",
            "sigismember",
            "sigprocmask",
            "sigsuspend",
            "sigaction",
            "sigpending",
            "sigwait",
            "sigwaitinfo",
            "sigtimedwait",
            "sigqueue",
            "pthread_sigmask",
            "pthread_kill",
            "psiginfo",
            "psignal",
            "killpg",
            "sigaltstack",
            "sighold",
            "sigignore",
            "siginterrupt" ]
        },
        { new CIncludes("dlfcn.h", true),
          [
            "dlclose",
            "dlerror",
            "dlopen",
            "dlsym",
            "dlvsym",
            "dladdr",
            "dlinfo" ]
        },
        { new CIncludes("sys/stat.h", true),
          [
            "stat",
            "fstat",
            "lstat",
            "fstatat",
            "statx",
            "chmod",
            "fchmod",
            "fchmodat",
            "umask",
            "mkdir",
            "mkfifo",
            "mkdirat",
            "mkfifoat",
            "mknod",
            "mknodat",
            "futimens",
            "utimensat"
            ]
        },
        { "sys/statvfs.h",
          [
            "statvfs",
            "fstatvfs"
            ]
        },
        { new CIncludes("termios.h", true),
          [
            "cfgetospeed",
            "cfgetispeed",
            "cfsetospeed",
            "cfsetispeed",
            "tcgetattr",
            "tcsetattr",
            "tcsendbreak",
            "tcdrain",
            "tcflush",
            "tcflow",
            "tcgetsid" ]
        },
        { new CIncludes("sys/mount.h", true),
            [
                "mount",
                "umount",
                "umount2" ]
        },
        { new CIncludes([ "poll.h", "signal.h" /* sigset_t */ ], true),
            [
                "poll",
                "ppoll" ]
        },
        { new CIncludes("sys/mman.h", true),
            [
                "mmap",
                "munmap",
                "mprotect",
                "msync",
                "mlock",
                "mlock2",
                "munlock",
                "mlockall",
                "munlockall",
                "mremap",
                "remap_file_pages",
                "memfd_create",
                "madvise",
                "mincore" ]
        },
        { new CIncludes("sys/eventfd.h", true),
            [
                "eventfd" ]
        },
        { new CIncludes("sys/mman.h", true),
            [
                "pkey_alloc",
                "pkey_free",
                "pkey_mprotect" ]
        },
        { "time.h",
            [
                "clock_gettime",
                "clock_settime",
                "clock_getres",
                "clock_nanosleep",
                "nanosleep" ]
        },
        { new CIncludes(["sys/types.h", "sys/resource.h"], GnuSource: true),
            [
                "getrlimit",
                "setrlimit",
                "prlimit",
                "getrusage",
                "getpriority",
                "setpriority" ]
        },
        { new CIncludes(["sys/uio.h", "sys/sendfile.h", "unistd.h"], GnuSource: true),
            [
                "readv",
                "writev",
                "preadv",
                "pwritev",
                "preadv2",
                "pwritev2",
                "process_vm_readv",
                "process_vm_writev",
                "sendfile",
                "copy_file_range" ]
        },
        { "sys/inotify.h",
            [
                "inotify_init",
                "inotify_init1",
                "inotify_add_watch",
                "inotify_rm_watch" ]
        },
        { "sys/signalfd.h", ["signalfd"] },
        { "sys/timerfd.h",
            [
                "timerfd_create",
                "timerfd_settime",
                "timerfd_gettime" ]
        },
        { "sys/random.h", ["getrandom"] },
        { "sys/prctl.h", ["prctl"] },
        { "sys/utsname.h", ["uname"] },
        { "sys/wait.h", ["waitid"] },
        { new CIncludes(["stdio.h", "sys/file.h"], GnuSource: true),
            [
                "renameat2",
                "flock" ]
        },
        { "sys/xattr.h",
            [
                "setxattr",
                "lsetxattr",
                "fsetxattr",
                "getxattr",
                "lgetxattr",
                "fgetxattr",
                "listxattr",
                "llistxattr",
                "flistxattr",
                "removexattr",
                "lremovexattr",
                "fremovexattr" ]
        },
        { "sched.h",
            [
                "sched_setscheduler",
                "sched_getparam",
                "sched_setparam" ]
        }
    };
}
