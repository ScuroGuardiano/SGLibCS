<!-- ==================================== -->
<!-- ====== AI TRANSPARENCY NOTICE ====== -->
<!-- This file was co-authored with an AI -->
<!-- -->
<!-- Model: Claude Opus 5.5 -->
<!-- ==================================== -->

# ScuroGuardiano.LibC

Raw .NET bindings for the Linux C library (glibc) and kernel interfaces: functions, constants and
structs with their C names and layouts, for `linux-x64`, `linux-arm64` and `linux-arm`.

> [!NOTE]
> **This is a fork of [Tmds.LibC](https://github.com/tmds/Tmds.LibC) by
> [Tom Deseyn](https://github.com/tmds)**, which is archived. All credit for the original design goes to
> Tom Deseyn. The fork is updated to the Linux 7.3 UAPI, targets .NET Standard 2.0 (like the original) and
> .NET 11, and is released under the same MIT license (see [LICENSE](LICENSE)).
>
> The changes in this fork were made with the help of an AI assistant (Claude). Every constant, struct
> layout and function signature is checked against the C headers by the tests, on each architecture.

```cs
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

unsafe
{
    int fd;
    fixed (byte* path = "/etc/hostname"u8)
    {
        fd = open(path, O_RDONLY | O_CLOEXEC);
    }

    if (fd == -1)
    {
        int error = errno; // read it right away, see below
        Console.WriteLine($"open failed: errno {error}");
    }
}
```

The API is C, not .NET: pointers, `byte*` NUL-terminated strings, `-1` and `errno` for errors. It is
meant as a building block for higher-level, safe wrappers.

`errno` is the value the last binding saved (`Marshal.GetLastPInvokeError()`, or `GetLastWin32Error()` on
.NET Standard). The runtime makes P/Invoke calls of its own (formatting a number can load ICU, for
example), and those overwrite it: copy `errno` into a local right after the call that failed, before
doing anything else.

## What changed compared to Tmds.LibC

- **Namespace** `ScuroGuardiano.LibC`.
- **Targets .NET Standard 2.0 and .NET 11.** The bindings are declared once, with `LibraryImport`:
  - **net11.0**: the LibraryImport source generator with `DisableRuntimeMarshalling` (trimming and
    NativeAOT compatible, no runtime marshalling).
  - **netstandard2.0** (.NET Core 2.0+, Mono, ...): the same declarations are compiled into
    `[DllImport]` externs by a small source generator in `tools/DllImportGenerator`, because the
    LibraryImport generator needs .NET 7. Every signature is blittable, so both builds call the native
    functions the same way, and their public API is identical; the tests run against both.
- **Removed `fork`, `vfork`, `clone` and `daemon`** (`daemon` forks too). A .NET process is always
  multi-threaded (GC, finalizer, JIT and thread-pool threads), and after `fork()` in a multi-threaded
  process the child may only call async-signal-safe functions until it calls `exec` — anything else,
  managed code included, is undefined behaviour (the child has one thread, and locks held by the other
  threads stay locked forever). See [POSIX `fork()`](https://pubs.opengroup.org/onlinepubs/9799919799/functions/fork.html)
  and [signal-safety(7)](https://man7.org/linux/man-pages/man7/signal-safety.7.html).
  Start processes with `System.Diagnostics.Process` (or `posix_spawn`) instead.
- **Bug fixes**, checked against the C headers on every architecture:
  - `siginfo_t`: `si_errno` and `si_code` were swapped, and `si_utime`/`si_stime` were at the wrong
    offsets on 64-bit platforms. The 32-bit layout is now correct as well.
  - `sigval` members are `sival_int` and `sival_ptr`, as in C.
  - `io_sqring_offsets`/`io_cqring_offsets`: the last field is `user_addr` (Linux 6.5+), not `resv2`.
  - `statx` has the fields up to Linux 7.3 (`stx_mnt_id`, `stx_dio_*`, `stx_subvol`, `stx_atomic_write_*`).
  - Terminal speeds (`B*`) work on glibc 2.42 and later, where `B9600` with the old value 13 would
    have set 13 baud (see [Platform notes](#platform-notes)).
- **New in this fork** (Linux 7.3 UAPI):
  - ~1100 constants generated from the kernel headers (io_uring, mount API, pidfd, Landlock, futex2,
    `MADV_`/`MAP_`/`MFD_`, `F_`/`AT_`/`RESOLVE_`, `STATX_`, `SCHED_`, `RWF_`, `FALLOC_FL_`, inotify,
    timerfd/signalfd, `PR_` (prctl), `RLIMIT_`, `CLOCK_`, `SO_`/`IP_`/`IPV6_`/`TCP_`, ...) and the
    syscall numbers (`SYS_*`) of every syscall below.
  - glibc functions: `readv`/`writev`, `preadv`/`pwritev`(`2`), `process_vm_readv`/`writev`, `sendfile`,
    `copy_file_range`, `getrandom`, `renameat2`, `flock`, timerfd, `signalfd`, inotify, `prctl`,
    `getrlimit`/`setrlimit`/`prlimit`, `getrusage`, `getpriority`/`setpriority`, `waitid`, `clock_*`,
    `nanosleep`, `uname`, the xattr family, `pkey_*`, `sched_setscheduler`/`getparam`/`setparam`.
  - Syscalls called through `syscall()` (they do not depend on the glibc version):
    `pidfd_open`, `pidfd_send_signal`, `pidfd_getfd`, `close_range`, `faccessat2`, `fchmodat2`,
    `epoll_pwait2`, the new mount API (`fsopen`, `fsconfig`, `fsmount`, `fspick`, `move_mount`,
    `open_tree`, `open_tree_attr`, `mount_setattr`, `statmount`, `listmount`), Landlock
    (`landlock_create_ruleset`, `landlock_add_rule`, `landlock_restrict_self`), futex2 (`futex_waitv`,
    `futex_wake`, `futex_wait`, `futex_requeue`), `process_madvise`, `process_mrelease`, `memfd_secret`,
    `mseal`, `cachestat`, `setxattrat`/`getxattrat`/`listxattrat`/`removexattrat`, `file_getattr`/
    `file_setattr`, `sched_setattr`/`sched_getattr`, `membarrier`, `ioprio_get`/`ioprio_set`, `gettid`,
    `tgkill`.
  - The structs these need (`open_how`, `mount_attr`, `mnt_id_req`, `statmount`, `landlock_*_attr`,
    `futex_waitv`, `cachestat`, `sched_attr`, `file_attr`, `xattr_args`, `__kernel_timespec`, all the
    io_uring register/buffer-ring structs, `rlimit`, `rusage`, `timeval`, `itimerspec`, `utsname`,
    `signalfd_siginfo`, `inotify_event`, ...).
  - [`KernelFeatures`](#running-on-older-kernels): run-time detection of the syscalls above.

## Running on older kernels

The constants and structs come from the Linux 7.3 headers, but the library runs on any kernel .NET
runs on. Whether a newer syscall is usable is decided at run time, not from the kernel version:
distributions backport syscalls, and seccomp filters (containers) or sysctls (`kernel.io_uring_disabled`)
block syscalls the kernel has. `KernelFeatures` calls each syscall once, lazily, with arguments the
kernel rejects before doing anything, and caches the answer:

```cs
if (KernelFeatures.PidfdOpen)
{
    int pidfd = pidfd_open(pid, 0);
}

if (KernelFeatures.LandlockAbiVersion >= 4)
{
    // network rules (handled_access_net) are available
}

if (KernelFeatures.IoUring && KernelFeatures.IoUringOpSupported(IORING_OP_SEND_ZC))
{
    // ...
}
```

A missing syscall fails with `ENOSYS` (a seccomp filter may answer `EPERM`), so code that calls one
without checking first gets an ordinary error. Flags and struct fields that are newer than the running
kernel are rejected by the kernel when used (usually `EINVAL` or `E2BIG`); extensible structs
(`open_how`, `mount_attr`, `sched_attr`, `landlock_ruleset_attr`, ...) can be passed with their 7.3
size as long as the fields the kernel does not know stay zero.

## Platform notes

- **glibc only** (not musl). One assembly per platform: constants, layouts and entry points differ, and
  the package picks the right one by runtime identifier (`runtimes/<rid>/lib`).
- **32-bit ARM** uses the `_FILE_OFFSET_BITS=64` entry points (`off_t` is 64-bit), but `time_t` is
  32-bit as in glibc's default ABI and overflows in 2038. The syscalls bound here take
  `__kernel_timespec`, which is 64-bit everywhere. `memfd_secret` does not exist there (`ENOSYS`), and
  `mseal` is 64-bit only.
- The stat family (`stat`, `fstat`, `lstat`, `fstatat`, `mknod`, `mknodat`) is bound to glibc's
  `__xstat`-style symbols, which every glibc version exports, so the bindings work on glibc older than 2.33.
- `waitid` and friends race with the .NET runtime, which reaps the children it starts from its own
  SIGCHLD handler.
- **Terminal speeds follow the running glibc.** glibc 2.42 changed `speed_t`: `B9600` used to be the
  CBAUD code 13, now it is 9600, and `cfgetospeed`/`cfsetospeed`/`cfgetispeed`/`cfsetispeed` became new
  `GLIBC_2.42` symbols (the old ones stay as compat symbols for old binaries). A P/Invoke binds the
  newest version, so the `B*` constants (and `EXTA`/`EXTB`) are worked out at runtime: the baud rate on
  glibc ≥ 2.42, the CBAUD code before, just as a C program compiled against that glibc sees them. Use the
  constants, not numbers; `B9600 == 9600` tells which encoding is in use. `c_cflag & CBAUD` holds the
  kernel's CBAUD code on every version.

## Where things are

`Sources/` mirrors the C headers: a function, struct or constant is in the file named after the header
that declares it, as in `#include`. `openat2` and `struct open_how` are in `Sources/linux.common/fcntl.cs`
(glibc 2.43 declares them in `<fcntl.h>`), `MAP_SHARED` in `sys/mman.cs`, `IORING_OP_*` in
`linux/io_uring.g.cs`.

- `linux.common/<header>.cs`: the same on every platform; `<header>.g.cs` next to it holds the
  generated constants of that header (see [Generated constants](#generated-constants)).
- `linux.specific/<header>.<variant>.cs`: what differs between platforms, chosen by `Sources.targets`:
  `arch-x64`/`arch-arm64`/`arch-arm32` (values, layouts), `bits-32`/`bits-64`, `off32`/`off64`
  (32-bit platforms use the `*64` entry points), `lsb` (Linux Standard Base symbols such as `__xstat`).
- The header is the glibc one when glibc declares the name (`<sys/mount.h>` for `MOUNT_ATTR_*`,
  `<sys/prctl.h>` for `PR_*`), otherwise the kernel UAPI one (`<linux/landlock.h>`). Syscalls that no
  header declares sit with their structs and constants (`landlock_create_ruleset` in `linux/landlock.cs`)
  or next to their glibc relatives (`faccessat2` in `unistd.cs`, `fchmodat2` in `sys/stat.cs`).
  Typedefs shared by many headers are in the POSIX one: `pid_t`, `off_t`, `size_t`, ... in
  `sys/types.cs`, `timespec` in `time.cs`, `sigset_t` in `signal.cs`.
- Not headers: `KernelFeatures.cs`, `linux.specific/SizeOf.arch-*.cs` (struct sizes, for the tests) and
  `LibraryNames.glibc.cs`.

## Building and testing

```bash
dotnet build LibC.slnx
```

The tests compile small C programs with static asserts that compare every constant, struct layout and
function signature with the C headers, so they need `gcc`, `readelf`, `libbluetooth-dev` and the
**Linux 7.3 UAPI headers** (distributions ship older ones). Install those without building a kernel:

```bash
tools/install-kernel-headers.sh 7.3 ~/linux-headers-7.3
```

```bash
C_INCLUDE_PATH=~/linux-headers-7.3 dotnet test --project ScuroGuardiano.LibC.Tests
```

That tests the net11.0 build; for the .NET Standard one:

```bash
C_INCLUDE_PATH=~/linux-headers-7.3 dotnet test --project ScuroGuardiano.LibC.Tests -p:LibCTargetFramework=netstandard2.0
```

The tests check the platform of the machine that runs them. For an architecture you cannot run (CI
checks `linux-arm` this way), `tools/check-cross.sh` checks the layouts, `SizeOf`, constants, syscall
numbers and glibc symbols of its assembly with clang and the cross glibc (`libc6-dev-armhf-cross`):

```bash
tools/install-kernel-headers.sh 7.3 arm ~/linux-headers-7.3-arm
```

```bash
tools/check-cross.sh arm32 ~/linux-headers-7.3-arm
```

(add `netstandard2.0` as a third argument for the .NET Standard build).

### Generated constants

`Sources/linux.common/**/*.g.cs` and `Sources/linux.specific/**/*.g.arch-*.cs` are generated by
`tools/generate-constants.sh` from the list in `tools/constants.spec` and the kernel headers of all
three architectures (it evaluates them with `clang --target=...`, no cross toolchain needed). Each
constant goes to the file of the header its `@file` line names, and generated files that are no
longer produced are deleted. To update them, for example for a newer kernel:

```bash
for a in x86 arm64 arm; do tools/install-kernel-headers.sh 7.3 $a ~/linux-headers/$a; done
```

```bash
tools/generate-constants.sh ~/linux-headers
```

Constants written by hand in `Sources/` are never generated over.

## License

MIT, see [LICENSE](LICENSE). Copyright (c) 2019 Tom Deseyn, copyright (c) 2026 Scuro Guardiano.
