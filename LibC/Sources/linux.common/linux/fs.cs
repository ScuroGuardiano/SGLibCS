// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC;

/// <summary>Argument of <see cref="LibC.file_getattr"/> and <see cref="LibC.file_setattr"/> (FS_XFLAG_* flags).</summary>
public struct file_attr
{
    public ulong fa_xflags;
    public uint fa_extsize;
    public uint fa_nextents;
    public uint fa_projid;
    public uint fa_cowextsize;
}

public static unsafe partial class LibC
{
    /// <summary>Linux 6.17+ (raw syscall).</summary>
    public static int file_getattr(int dfd, byte* filename, file_attr* attr, size_t size, uint at_flags)
        => (int)syscall(SYS_file_getattr, dfd, filename, attr, size, at_flags);
    /// <summary>Linux 6.17+ (raw syscall).</summary>
    public static int file_setattr(int dfd, byte* filename, file_attr* attr, size_t size, uint at_flags)
        => (int)syscall(SYS_file_setattr, dfd, filename, attr, size, at_flags);
}
