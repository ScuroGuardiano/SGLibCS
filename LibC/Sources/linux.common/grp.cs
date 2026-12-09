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

public unsafe static partial class LibC
{
    [LibraryImport(libc)]
    public static partial int getgrnam_r(byte* name, group* grp, byte* buffer, size_t buflen, group** result);
}
