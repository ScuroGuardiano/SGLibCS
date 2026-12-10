// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ScuroGuardiano.LibC.Tests;

public class StructTests
{
    // Fields whose size differs on purpose.
    private static readonly HashSet<string> SkipSizeCheck =
    [
        // Linux uses size_t, POSIX int.
        "msghdr.msg_controllen",
        "msghdr.msg_iovlen",
        "cmsghdr.cmsg_len",
    ];

    // Fields named differently from C: a C# member cannot have the name of its type, and an array of
    // structs cannot be a fixed buffer.
    private static readonly HashSet<string> RenamedFields =
    [
        "ip_opts.ip_opts_",
        "scm_timestamping.ts0",
        "scm_timestamping.ts1",
        "scm_timestamping.ts2",
    ];

    [Theory]
    [MemberData(nameof(Data))]
    public void Struct_MatchesTheCLayout(CIncludes includes, Type type)
    {
        var name = type.Name;
        var structName = CType.GetName(name);

        using var program = new CProgram();
        program.Define("_GNU_SOURCE");
        program.Include(includes);
        program.Include("stddef.h");
        program.AppendLine("#define member_size(type, member) sizeof(((type *)0)->member)");
        program.AppendLine("typedef long syscall_arg;");
        program.AppendLine("typedef long long_t;");
        program.AppendLine("typedef unsigned long ulong_t;");

        foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.NonPublic))
        {
            var fieldName = CFieldName(field.Name);
            if (fieldName is null || RenamedFields.Contains($"{name}.{fieldName}"))
            {
                continue;
            }

            var offset = Marshal.OffsetOf(type, field.Name).ToInt32();
            program.StaticAssert($"offsetof({structName}, {fieldName}) == {offset}", $"{name}.{fieldName} is not at expected offset");

            if (SkipSizeCheck.Contains($"{name}.{fieldName}"))
            {
                continue;
            }

            var (fieldType, length) = field.GetCustomAttribute<FixedBufferAttribute>() is { } buffer
                ? (buffer.ElementType, buffer.Length)
                : (field.FieldType, 1);
            program.StaticAssert($"member_size({structName}, {fieldName}) == {Marshal.SizeOf(fieldType) * length}", $"{name}.{fieldName} is not of expected size");
        }

        program.StaticAssert($"sizeof({structName}) == {Marshal.SizeOf(type)}", $"{structName} does not have expected size");
        program.Compile();
    }

    [Theory]
    [MemberData(nameof(Data))]
    public void SizeOf_MatchesTheStruct(CIncludes includes, Type type)
    {
        _ = includes;
        var property = typeof(SizeOf).GetProperty(type.Name);
        Assert.True(property is not null, $"SizeOf.{type.Name} is missing");
        Assert.Equal(Marshal.SizeOf(type), (ushort)property.GetValue(null)!);
    }

    // Not in the C headers: aio_ring is the kernel's ring layout, aio_context_t (an integer in C) is a view of it.
    private static readonly HashSet<string> NotInHeaders = ["aio_ring", "aio_context_t"];

    [Fact]
    public void EveryStruct_IsChecked()
    {
        var checkedTypes = Data.Select(row => row.Data.Item2).ToHashSet();
        var missing = Bindings.Assembly.GetTypes()
            .Where(t => t.IsValueType && t.IsPublic && !t.IsEnum && !checkedTypes.Contains(t) && !NotInHeaders.Contains(t.Name))
            .Select(t => t.Name)
            .ToArray();

        Assert.True(missing.Length == 0, $"Structs missing from StructTests.Data: {string.Join(", ", missing)}");
    }

    [Fact]
    public void EverySizeOf_HasAStruct()
    {
        foreach (var property in typeof(SizeOf).GetProperties())
        {
            Assert.True(Bindings.Assembly.GetTypes().Any(t => t.Name == property.Name), $"SizeOf.{property.Name} has no matching struct");
        }
    }

    /// <summary>
    /// The C name of a field: backing fields of properties and fields with one leading underscore map to
    /// the C member; fields starting with two underscores are private padding.
    /// </summary>
    private static string? CFieldName(string fieldName) => fieldName switch
    {
        ['<', ..] => fieldName[1..fieldName.IndexOf('>', StringComparison.Ordinal)],
        ['_', '_', ..] => null,
        ['_', ..] => fieldName[1..],
        _ => fieldName,
    };

    public static TheoryData<CIncludes, Type> Data => new()
    {
        { "sys/uio.h", typeof(iovec) },
        { "sys/socket.h", typeof(ucred) },
        { "sys/socket.h", typeof(mmsghdr) },
        { "sys/socket.h", typeof(linger) },
        { "sys/socket.h", typeof(sockaddr) },
        { "sys/socket.h", typeof(sockaddr_storage) },
        { "sys/socket.h", typeof(cmsghdr) },
        { "sys/socket.h", typeof(msghdr) },
        { "netinet/in.h", typeof(in_addr) },
        { "netinet/in.h", typeof(in6_addr) },
        { "netinet/in.h", typeof(sockaddr_in) },
        { "netinet/in.h", typeof(sockaddr_in6) },
        { "netinet/in.h", typeof(ipv6_mreq) },
        { "netinet/in.h", typeof(ip_opts) },
        { "netinet/in.h", typeof(ip_mreq) },
        { "netinet/in.h", typeof(ip_mreqn) },
        { "netinet/in.h", typeof(ip_mreq_source) },
        { "netinet/in.h", typeof(group_req) },
        { "netinet/in.h", typeof(group_source_req) },
        { "netinet/in.h", typeof(group_filter) },
        { "netinet/in.h", typeof(in_pktinfo) },
        { "netinet/in.h", typeof(in6_pktinfo) },
        { "netinet/in.h", typeof(ip6_mtuinfo) },
        { "fcntl.h", typeof(flock) },
        { "fcntl.h", typeof(file_handle) },
        { "fcntl.h", typeof(f_owner_ex) },
        { "sys/un.h", typeof(sockaddr_un) },
        { "sys/epoll.h", typeof(epoll_data_t) },
        { "sys/epoll.h", typeof(epoll_event) },
        { new CIncludes(["linux/time.h" /* timespec */, "linux/errqueue.h"]), typeof(sock_extended_err) },
        { new CIncludes(["linux/time.h" /* timespec */, "linux/errqueue.h" ]), typeof(scm_timestamping) },
        { "sys/types.h", typeof(size_t) },
        { "sys/types.h", typeof(ssize_t) },
        { "sys/socket.h", typeof(sa_family_t) },
        { "sys/types.h", typeof(pid_t) },
        { "sys/types.h", typeof(uid_t) },
        { "sys/types.h", typeof(gid_t) },
        { "sys/socket.h", typeof(socklen_t) },
        { "sys/types.h", typeof(off_t) },
        { "sys/time.h", typeof(time_t) },
        { "sys/time.h", typeof(timespec) },
        { "sys/types.h", typeof(mode_t) },
        { "sys/types.h", typeof(syscall_arg) },
        { "sys/types.h", typeof(long_t) },
        { "sys/ioctl.h", typeof(winsize) },
        { "sched.h", typeof(cpu_set_t) },
        { "signal.h", typeof(sigval) },
        { "signal.h", typeof(siginfo_t) },
        { "signal.h", typeof(sigaction) },
        { "signal.h", typeof(sigevent_t) },
        { "signal.h", typeof(stack_t) },
        { "signal.h", typeof(sigset_t) },
        { "signal.h", typeof(pthread_t) },
        { "sys/types.h", typeof(clock_t) },
        { "dlfcn.h", typeof(Dl_info) },
        { "sys/stat.h", typeof(dev_t) },
        { "sys/stat.h", typeof(ino_t) },
        { "sys/stat.h", typeof(nlink_t) },
        { "sys/stat.h", typeof(blksize_t) },
        { "sys/stat.h", typeof(blkcnt_t) },
        { "sys/stat.h", typeof(stat) },
        { "sys/statvfs.h", typeof(statvfs) },
        { "sys/types.h", typeof(fsblkcnt_t) },
        { "sys/types.h", typeof(fsfilcnt_t) },
        { "sys/types.h", typeof(ulong_t) },
        { "termios.h", typeof(termios) },
        { "poll.h", typeof(pollfd) },
        { "linux/if_packet.h", typeof(sockaddr_ll) },
        { "linux/if_packet.h", typeof(packet_mreq) },
        { "sys/stat.h", typeof(statx) },
        { "sys/stat.h", typeof(statx_timestamp) },
        { new CIncludes(["bluetooth/bluetooth.h", "bluetooth/hci.h"]),  typeof(sockaddr_hci) },
        { new CIncludes(["bluetooth/bluetooth.h", "bluetooth/l2cap.h"]), typeof(sockaddr_l2) },
        { "grp.h", typeof(group) },
        { "linux/io_uring.h", typeof(io_uring_sqe) },
        { "linux/io_uring.h", typeof(io_uring_cqe) },
        { "linux/io_uring.h", typeof(io_sqring_offsets) },
        { "linux/io_uring.h", typeof(io_cqring_offsets) },
        { "linux/io_uring.h", typeof(io_uring_params) },
        { "linux/io_uring.h", typeof(io_uring_files_update) },
        { "linux/io_uring.h", typeof(io_uring_probe_op) },
        { "linux/io_uring.h", typeof(io_uring_probe) },
        { "linux/openat2.h", typeof(open_how) },
        { "linux/io_uring.h", typeof(io_uring_region_desc) },
        { "linux/io_uring.h", typeof(io_uring_mem_region_reg) },
        { "linux/io_uring.h", typeof(io_uring_rsrc_register) },
        { "linux/io_uring.h", typeof(io_uring_rsrc_update) },
        { "linux/io_uring.h", typeof(io_uring_rsrc_update2) },
        { "linux/io_uring.h", typeof(io_uring_restriction) },
        { "linux/io_uring.h", typeof(io_uring_clock_register) },
        { "linux/io_uring.h", typeof(io_uring_buf) },
        { "linux/io_uring.h", typeof(io_uring_buf_ring) },
        { "linux/io_uring.h", typeof(io_uring_buf_reg) },
        { "linux/io_uring.h", typeof(io_uring_buf_status) },
        { "linux/io_uring.h", typeof(io_uring_napi) },
        { "linux/io_uring.h", typeof(io_uring_reg_wait) },
        { "linux/io_uring.h", typeof(io_uring_getevents_arg) },
        { "linux/io_uring.h", typeof(io_uring_sync_cancel_reg) },
        { "linux/io_uring.h", typeof(io_uring_file_index_range) },
        { "linux/io_uring.h", typeof(io_uring_recvmsg_out) },
        { "linux/time_types.h", typeof(__kernel_timespec) },
        { "sys/time.h", typeof(timeval) },
        { "time.h", typeof(itimerspec) },
        { "sys/resource.h", typeof(rlimit) },
        { "sys/resource.h", typeof(rusage) },
        { "sys/inotify.h", typeof(inotify_event) },
        { "sys/signalfd.h", typeof(signalfd_siginfo) },
        { "sys/utsname.h", typeof(utsname) },
        { "sched.h", typeof(sched_param) },
        { "linux/sched/types.h", typeof(sched_attr) },
        { "linux/xattr.h", typeof(xattr_args) },
        { "linux/fs.h", typeof(file_attr) },
        { "linux/landlock.h", typeof(landlock_ruleset_attr) },
        { "linux/landlock.h", typeof(landlock_path_beneath_attr) },
        { "linux/landlock.h", typeof(landlock_net_port_attr) },
        { "linux/futex.h", typeof(futex_waitv) },
        { "linux/mount.h", typeof(mount_attr) },
        { "linux/mount.h", typeof(mnt_id_req) },
        { "linux/mount.h", typeof(statmount) },
        { "linux/mman.h", typeof(cachestat_range) },
        { "linux/mman.h", typeof(cachestat) },
        { "linux/aio_abi.h", typeof(io_event) },
        { "linux/aio_abi.h", typeof(iocb) },
    };
}
