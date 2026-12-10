// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public struct mount_attr
{
    public ulong attr_set;
    public ulong attr_clr;
    public ulong propagation;
    public ulong userns_fd;
}

public struct mnt_id_req
{
    public uint size;
    /// <summary>Also <c>mnt_fd</c>.</summary>
    public uint mnt_ns_fd;
    public ulong mnt_id;
    public ulong param;
    public ulong mnt_ns_id;
}

/// <summary>
/// Header of the <see cref="LibC.statmount"/> buffer. The <c>[str]</c> fields are offsets into the string
/// area that follows the header (<c>sizeof(statmount)</c> bytes from the start of the buffer).
/// </summary>
public unsafe struct statmount
{
    public uint size;
    public uint mnt_opts;
    public ulong mask;
    public uint sb_dev_major;
    public uint sb_dev_minor;
    public ulong sb_magic;
    public uint sb_flags;
    public uint fs_type;
    public ulong mnt_id;
    public ulong mnt_parent_id;
    public uint mnt_id_old;
    public uint mnt_parent_id_old;
    public ulong mnt_attr;
    public ulong mnt_propagation;
    public ulong mnt_peer_group;
    public ulong mnt_master;
    public ulong propagate_from;
    public uint mnt_root;
    public uint mnt_point;
    public ulong mnt_ns_id;
    public uint fs_subtype;
    public uint sb_source;
    public uint opt_num;
    public uint opt_array;
    public uint opt_sec_num;
    public uint opt_sec_array;
    public ulong supported_mask;
    public uint mnt_uidmap_num;
    public uint mnt_uidmap;
    public uint mnt_gidmap_num;
    public uint mnt_gidmap;
    private fixed ulong __spare2[43];

    /// <summary>The string area: <c>str</c> in C.</summary>
    public static byte* str(statmount* buf) => (byte*)(buf + 1);
}

public static unsafe partial class LibC
{
    public static ulong_t MS_RDONLY => 1;

    public static ulong_t MS_NOSUID => 2;

    public static ulong_t MS_NODEV => 4;

    public static ulong_t MS_NOEXEC => 8;

    public static ulong_t MS_SYNCHRONOUS => 16;

    public static ulong_t MS_REMOUNT => 32;

    public static ulong_t MS_MANDLOCK => 64;

    public static ulong_t MS_DIRSYNC => 128;

    public static ulong_t MS_NOATIME => 1024;

    public static ulong_t MS_NODIRATIME => 2048;

    public static ulong_t MS_BIND => 4096;

    public static ulong_t MS_MOVE => 8192;

    public static ulong_t MS_REC => 16384;

    public static ulong_t MS_SILENT => 32768;

    public static ulong_t MS_POSIXACL => 1 << 16;

    public static ulong_t MS_UNBINDABLE => 1 << 17;

    public static ulong_t MS_PRIVATE => 1 << 18;

    public static ulong_t MS_SLAVE => 1 << 19;

    public static ulong_t MS_SHARED => 1 << 20;

    public static ulong_t MS_RELATIME => 1 << 21;

    public static ulong_t MS_KERNMOUNT => 1 << 22;

    public static ulong_t MS_I_VERSION =>  1 << 23;

    public static ulong_t MS_STRICTATIME => 1 << 24;

    public static ulong_t MS_ACTIVE => 1 << 30;

    public static ulong_t MS_NOUSER => 1U << 31;

    public static int MNT_FORCE => 1;
    
    public static int MNT_DETACH => 2;
    
    public static int MNT_EXPIRE => 4;
    
    public static int UMOUNT_NOFOLLOW => 8;
    
    [LibraryImport(libc, SetLastError = true)]
    public static partial int mount(byte* source, byte* target, byte* filesystemtype, ulong_t mountflags, void* data);
    
    [LibraryImport(libc, SetLastError = true)]
    public static partial int umount(byte* target);
    
    [LibraryImport(libc, SetLastError = true)]
    public static partial int umount2(byte* target, int flags);

    // The new mount API (raw syscalls).
    /// <summary>Linux 5.2+.</summary>
    public static int fsopen(byte* fsname, uint flags)
        => (int)syscall(SYS_fsopen, fsname, flags);
    /// <summary>Linux 5.2+.</summary>
    public static int fsconfig(int fd, uint cmd, byte* key, void* value, int aux)
        => (int)syscall(SYS_fsconfig, fd, cmd, key, value, aux);
    /// <summary>Linux 5.2+.</summary>
    public static int fsmount(int fd, uint flags, uint attr_flags)
        => (int)syscall(SYS_fsmount, fd, flags, attr_flags);
    /// <summary>Linux 5.2+.</summary>
    public static int fspick(int dfd, byte* path, uint flags)
        => (int)syscall(SYS_fspick, dfd, path, flags);
    /// <summary>Linux 5.2+.</summary>
    public static int move_mount(int from_dfd, byte* from_path, int to_dfd, byte* to_path, uint flags)
        => (int)syscall(SYS_move_mount, from_dfd, from_path, to_dfd, to_path, flags);
    /// <summary>Linux 5.2+.</summary>
    public static int open_tree(int dfd, byte* filename, uint flags)
        => (int)syscall(SYS_open_tree, dfd, filename, flags);
    /// <summary>Linux 6.15+.</summary>
    public static int open_tree_attr(int dfd, byte* filename, uint flags, mount_attr* attr, size_t size)
        => (int)syscall(SYS_open_tree_attr, dfd, filename, flags, attr, size);
    /// <summary>Linux 5.12+.</summary>
    public static int mount_setattr(int dfd, byte* path, uint flags, mount_attr* attr, size_t size)
        => (int)syscall(SYS_mount_setattr, dfd, path, flags, attr, size);
    /// <summary>Linux 6.8+.</summary>
    public static int statmount(mnt_id_req* req, statmount* buf, size_t bufsize, uint flags)
        => (int)syscall(SYS_statmount, req, buf, bufsize, flags);
    /// <summary>Linux 6.8+. Returns the number of IDs written.</summary>
    public static ssize_t listmount(mnt_id_req* req, ulong* mnt_ids, size_t nr_mnt_ids, uint flags)
        => syscall(SYS_listmount, req, mnt_ids, nr_mnt_ids, flags);
}
