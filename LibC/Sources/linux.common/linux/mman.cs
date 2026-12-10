// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC;

public struct cachestat_range
{
    public ulong off;
    public ulong len;
}

public struct cachestat
{
    public ulong nr_cache;
    public ulong nr_dirty;
    public ulong nr_writeback;
    public ulong nr_evicted;
    public ulong nr_recently_evicted;
}

public static unsafe partial class LibC
{
    public static int MADV_SOFT_OFFLINE => 101;
    /// <summary>Linux 6.5+.</summary>
    public static int cachestat(uint fd, cachestat_range* cstat_range, cachestat* cstat, uint flags)
        => (int)syscall(SYS_cachestat, fd, cstat_range, cstat, flags);
}
