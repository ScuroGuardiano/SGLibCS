// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC.Tests;

/// <summary>Maps binding type names to the C type names used in the generated programs.</summary>
internal static class CType
{
    // Typedefs: used without the 'struct' keyword.
    private static readonly HashSet<string> Typedefs =
    [
        "epoll_data_t", "size_t", "ssize_t", "sa_family_t", "pid_t", "uid_t", "gid_t", "socklen_t", "off_t",
        "time_t", "mode_t", "cpu_set_t", "stack_t", "siginfo_t", "sigset_t", "pthread_t", "clock_t",
        "sigevent_t", "Dl_info", "dev_t", "ino_t", "nlink_t", "blksize_t", "blkcnt_t", "fsfilcnt_t",
        "fsblkcnt_t", "rlim_t", "aio_context_t", "clockid_t", "idtype_t",
    ];

    private static readonly HashSet<string> Unions = ["sigval"];

    public static string GetName(string dotnetName) => dotnetName switch
    {
        "Void" => "void",
        "SByte" => "int8_t",
        "Byte" => "uint8_t",
        "Int16" => "int16_t",
        "UInt16" => "uint16_t",
        "Int32" => "int32_t",
        "UInt32" => "uint32_t",
        "Int64" => "int64_t",
        "UInt64" => "uint64_t",
        "long_t" or "syscall_arg" => "long",
        "ulong_t" => "unsigned long",
        _ when Typedefs.Contains(dotnetName) => dotnetName,
        _ when Unions.Contains(dotnetName) => $"union {dotnetName}",
        _ => $"struct {dotnetName}",
    };

    public static string GetName(Type type)
    {
        var name = type.Name;
        var withoutPointer = name.TrimEnd('*');
        return GetName(withoutPointer) + new string('*', name.Length - withoutPointer.Length);
    }
}
