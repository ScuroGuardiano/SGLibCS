// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public static unsafe partial class LibC
{
    /// <summary>
    /// Waits for a state change of a child (or of the process a pidfd refers to, with <c>P_PIDFD</c>).
    /// </summary>
    /// <remarks>
    /// The .NET runtime reaps the children it starts (System.Diagnostics.Process) from its own SIGCHLD
    /// handler: waiting for them here, or with P_ALL, races with it. Use <c>WNOWAIT</c> to observe a child
    /// without reaping it.
    /// </remarks>
    [LibraryImport(libc, SetLastError = true)]
    public static partial int waitid(int idtype, uint id, siginfo_t* infop, int options);
}
