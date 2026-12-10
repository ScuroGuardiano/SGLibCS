// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public unsafe struct group
{
    public byte* gr_name;
    public byte* gr_passwd;
    public gid_t gr_gid;
    public byte **gr_mem;
}

public static unsafe partial class LibC
{
    [LibraryImport(libc)]
    public static partial int getgrnam_r(byte* name, group* grp, byte* buffer, size_t buflen, group** result);

    [LibraryImport(libc, SetLastError = true)]
    public static partial int setgroups(size_t size, gid_t* list);
}
