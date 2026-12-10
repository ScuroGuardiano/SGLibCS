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

public static unsafe partial class LibC
{
    public static int ioctl(int fd, int request)
        => _ioctl(fd, (uint)request, 0);

    public static int ioctl(int fd, int request, int arg)
        => _ioctl(fd, (uint)request, arg);

    public static int ioctl(int fd, int request, void* arg)
        => _ioctl(fd, (uint)request, arg);

    [LibraryImport(libc, SetLastError = true, EntryPoint = "ioctl")]
    private static partial int _ioctl(int fd, syscall_arg request, syscall_arg arg);
}
