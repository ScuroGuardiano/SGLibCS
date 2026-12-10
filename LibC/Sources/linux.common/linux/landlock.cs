// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC;

/// <summary>
/// Newer kernels added fields at the end: pass the size of the fields your kernel knows (see the
/// ABI version from <c>landlock_create_ruleset(null, 0, LANDLOCK_CREATE_RULESET_VERSION)</c>) or keep the
/// unknown fields zero (the kernel accepts a larger struct whose extra bytes are zero).
/// </summary>
public struct landlock_ruleset_attr
{
    public ulong handled_access_fs;
    /// <summary>ABI 4+ (Linux 6.7).</summary>
    public ulong handled_access_net;
    /// <summary>ABI 6+ (Linux 6.12).</summary>
    public ulong scoped;
    public ulong quiet_access_fs;
    public ulong quiet_access_net;
    public ulong quiet_scoped;
}

// __attribute__((packed)): 12 bytes
[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential, Pack = 1)]
public struct landlock_path_beneath_attr
{
    public ulong allowed_access;
    public int parent_fd;
}

public struct landlock_net_port_attr
{
    public ulong allowed_access;
    public ulong port;
}

public static unsafe partial class LibC
{
    /// <summary>Linux 5.13+. Fails with EOPNOTSUPP when Landlock is disabled at boot.</summary>
    public static int landlock_create_ruleset(landlock_ruleset_attr* attr, size_t size, uint flags)
        => (int)syscall(SYS_landlock_create_ruleset, attr, size, flags);
    /// <summary>Linux 5.13+.</summary>
    public static int landlock_add_rule(int ruleset_fd, int rule_type, void* rule_attr, uint flags)
        => (int)syscall(SYS_landlock_add_rule, ruleset_fd, rule_type, rule_attr, flags);
    /// <summary>
    /// Linux 5.13+. Restricts the calling thread only: .NET runs code on many threads, so restrict
    /// before starting them or use <c>LANDLOCK_RESTRICT_SELF_TSYNC</c> where the kernel supports it.
    /// </summary>
    public static int landlock_restrict_self(int ruleset_fd, uint flags)
        => (int)syscall(SYS_landlock_restrict_self, ruleset_fd, flags);
}
