// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;

namespace ScuroGuardiano.LibC;

/// <summary>A submission queue entry. The unions of the C struct are fields at the same offset.</summary>
[StructLayout(LayoutKind.Explicit, Size = 64)]
public unsafe struct io_uring_sqe
{
    [FieldOffset(0)] public byte opcode;
    [FieldOffset(1)] public byte flags;
    [FieldOffset(2)] public ushort ioprio;
    [FieldOffset(4)] public int fd;

    [FieldOffset(8)] public ulong off;
    [FieldOffset(8)] public ulong addr2;
    [FieldOffset(8)] public uint cmd_op;

    [FieldOffset(16)] public ulong addr;
    [FieldOffset(16)] public ulong splice_off_in;
    [FieldOffset(16)] public uint level;
    [FieldOffset(20)] public uint optname;

    [FieldOffset(24)] public uint len;

    [FieldOffset(28)] public int rw_flags;
    [FieldOffset(28)] public uint fsync_flags;
    [FieldOffset(28)] public ushort poll_events;
    [FieldOffset(28)] public uint poll32_events;
    [FieldOffset(28)] public uint sync_range_flags;
    [FieldOffset(28)] public uint msg_flags;
    [FieldOffset(28)] public uint timeout_flags;
    [FieldOffset(28)] public uint accept_flags;
    [FieldOffset(28)] public uint cancel_flags;
    [FieldOffset(28)] public uint open_flags;
    [FieldOffset(28)] public uint statx_flags;
    [FieldOffset(28)] public uint fadvise_advice;
    [FieldOffset(28)] public uint splice_flags;
    [FieldOffset(28)] public uint rename_flags;
    [FieldOffset(28)] public uint unlink_flags;
    [FieldOffset(28)] public uint hardlink_flags;
    [FieldOffset(28)] public uint xattr_flags;
    [FieldOffset(28)] public uint msg_ring_flags;
    [FieldOffset(28)] public uint uring_cmd_flags;
    [FieldOffset(28)] public uint waitid_flags;
    [FieldOffset(28)] public uint futex_flags;
    [FieldOffset(28)] public uint install_fd_flags;
    [FieldOffset(28)] public uint nop_flags;
    [FieldOffset(28)] public uint pipe_flags;

    [FieldOffset(32)] public ulong user_data;

    [FieldOffset(40)] public ushort buf_index;
    [FieldOffset(40)] public ushort buf_group;
    [FieldOffset(42)] public ushort personality;

    [FieldOffset(44)] public int splice_fd_in;
    [FieldOffset(44)] public uint file_index;
    [FieldOffset(44)] public uint zcrx_ifq_idx;
    [FieldOffset(44)] public uint optlen;
    [FieldOffset(44)] public ushort addr_len;
    [FieldOffset(44)] public byte write_stream;

    [FieldOffset(48)] public ulong addr3;
    [FieldOffset(48)] public ulong attr_ptr;
    [FieldOffset(56)] public ulong attr_type_mask;
    [FieldOffset(48)] public ulong optval;

    /// <summary>The command area of IORING_OP_URING_CMD (<c>cmd</c> in C): 16 bytes, or 80 with IORING_SETUP_SQE128.</summary>
    public static byte* cmd(io_uring_sqe* sqe) => (byte*)sqe + 48;
}

public struct io_uring_cqe
{
    public ulong user_data;
    public int res;
    public uint flags;

    /// <summary>The extra 16 bytes of a ring set up with IORING_SETUP_CQE32 (<c>big_cqe</c> in C).</summary>
    public static unsafe ulong* big_cqe(io_uring_cqe* cqe) => (ulong*)(cqe + 1);
}

public struct io_sqring_offsets
{
    public uint head;
    public uint tail;
    public uint ring_mask;
    public uint ring_entries;
    public uint flags;
    public uint dropped;
    public uint array;
    public uint resv1;
    public ulong user_addr;
}

public struct io_cqring_offsets
{
    public uint head;
    public uint tail;
    public uint ring_mask;
    public uint ring_entries;
    public uint overflow;
    public uint cqes;
    public uint flags;
    public uint resv1;
    public ulong user_addr;
}

public unsafe struct io_uring_params
{
    public uint sq_entries;
    public uint cq_entries;
    public uint flags;
    public uint sq_thread_cpu;
    public uint sq_thread_idle;
    public uint features;
    public uint wq_fd;
    public fixed uint resv[3];
    public io_sqring_offsets sq_off;
    public io_cqring_offsets cq_off;
}

public struct io_uring_files_update
{
    public uint offset;
    public uint resv;
    public ulong fds;
}

public unsafe struct io_uring_region_desc
{
    public ulong user_addr;
    public ulong size;
    public uint flags;
    public uint id;
    public ulong mmap_offset;
    private fixed ulong __resv[4];
}

public unsafe struct io_uring_mem_region_reg
{
    public ulong region_uptr;
    public ulong flags;
    private fixed ulong __resv[2];
}

public struct io_uring_rsrc_register
{
    public uint nr;
    public uint flags;
    public ulong resv2;
    public ulong data;
    public ulong tags;
}

public struct io_uring_rsrc_update
{
    public uint offset;
    public uint resv;
    public ulong data;
}

public struct io_uring_rsrc_update2
{
    public uint offset;
    public uint resv;
    public ulong data;
    public ulong tags;
    public uint nr;
    public uint resv2;
}

public struct io_uring_probe_op
{
    public byte op;
    public byte resv;
    public ushort flags;
    public uint resv2;
}

public unsafe struct io_uring_probe
{
    public byte last_op;
    public byte ops_len;
    public ushort resv;
    public fixed uint resv2[3];

    public static io_uring_probe_op* ops(io_uring_probe* probe) => (io_uring_probe_op*)(probe + 1);
}

[StructLayout(LayoutKind.Explicit, Size = 16)]
public unsafe struct io_uring_restriction
{
    [FieldOffset(0)] public ushort opcode;
    [FieldOffset(2)] public byte register_op;
    [FieldOffset(2)] public byte sqe_op;
    [FieldOffset(2)] public byte sqe_flags;
    [FieldOffset(3)] public byte resv;
    [FieldOffset(4)] public fixed uint resv2[3];
}

public unsafe struct io_uring_clock_register
{
    public uint clockid;
    private fixed uint __resv[3];
}

public struct io_uring_buf
{
    public ulong addr;
    public uint len;
    public ushort bid;
    public ushort resv;
}

/// <summary>
/// A provided buffer ring: an array of <see cref="io_uring_buf"/> whose first entry's <c>resv</c> field is
/// the ring's tail.
/// </summary>
public unsafe struct io_uring_buf_ring
{
    public ulong resv1;
    public uint resv2;
    public ushort resv3;
    public ushort tail;

    public static io_uring_buf* bufs(io_uring_buf_ring* ring) => (io_uring_buf*)ring;
}

public unsafe struct io_uring_buf_reg
{
    public ulong ring_addr;
    public uint ring_entries;
    public ushort bgid;
    public ushort flags;
    public uint min_left;
    public fixed uint resv[5];
}

public unsafe struct io_uring_buf_status
{
    public uint buf_group;
    public uint head;
    public fixed uint resv[8];
}

public struct io_uring_napi
{
    public uint busy_poll_to;
    public byte prefer_busy_poll;
    public byte opcode;
    private ushort __pad;
    public uint op_param;
    public uint resv;
}

public unsafe struct io_uring_reg_wait
{
    public __kernel_timespec ts;
    public uint min_wait_usec;
    public uint flags;
    public ulong sigmask;
    public uint sigmask_sz;
    private fixed uint __pad[3];
    private fixed ulong __pad2[2];
}

public struct io_uring_getevents_arg
{
    public ulong sigmask;
    public uint sigmask_sz;
    public uint min_wait_usec;
    public ulong ts;
}

public unsafe struct io_uring_sync_cancel_reg
{
    public ulong addr;
    public int fd;
    public uint flags;
    public __kernel_timespec timeout;
    public byte opcode;
    private fixed byte __pad[7];
    private fixed ulong __pad2[3];
}

public struct io_uring_file_index_range
{
    public uint off;
    public uint len;
    public ulong resv;
}

public struct io_uring_recvmsg_out
{
    public uint namelen;
    public uint controllen;
    public uint payloadlen;
    public uint flags;
}

public static unsafe partial class LibC
{
    /// <summary>Linux 5.1+.</summary>
    public static int io_uring_setup(uint entries, io_uring_params* p)
        => (int)syscall(SYS_io_uring_setup, entries, p);

    /// <summary>
    /// Linux 5.1+. <paramref name="sig"/> is a <see cref="sigset_t"/>*, or with IORING_ENTER_EXT_ARG an
    /// <see cref="io_uring_getevents_arg"/>* whose size goes in <paramref name="argsz"/>.
    /// </summary>
    public static int io_uring_enter(int fd, uint to_submit, uint min_complete, uint flags, void* sig, size_t argsz)
        => (int)syscall(SYS_io_uring_enter, fd, to_submit, min_complete, flags, sig, argsz);

    /// <summary>Linux 5.1+.</summary>
    public static int io_uring_enter(int fd, uint to_submit, uint min_complete, uint flags, sigset_t* sig)
        => io_uring_enter(fd, to_submit, min_complete, flags, sig, NSIG / 8);

    /// <summary>Linux 5.1+.</summary>
    public static int io_uring_register(int fd, uint opcode, void* arg, uint nr_args)
        => (int)syscall(SYS_io_uring_register, fd, opcode, arg, nr_args);
}
