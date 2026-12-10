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

public unsafe struct pollfd
{
    public int fd { get; set; }
    public short events { get; set; }
    public short revents { get; set; }
}

public static unsafe partial class LibC
{
    public static short POLLIN => 0x001;
    public static short POLLPRI => 0x002;
    public static short POLLOUT => 0x004;
    public static short POLLERR => 0x008;
    public static short POLLHUP => 0x010;
    public static short POLLNVAL => 0x020;
    public static short POLLMSG => 0x400;
    public static short POLLRDHUP => 0x2000;

    [LibraryImport(libc, SetLastError = true)]
    public static partial int poll(pollfd* fds, ulong_t nfds, int timeout);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int ppoll(pollfd* fds, ulong_t nfds, timespec* timeout, sigset_t* sigmask);
}
