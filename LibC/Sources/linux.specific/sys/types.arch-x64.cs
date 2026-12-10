// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.LibC;

public partial struct nlink_t
{
    private ulong __value;
    internal ulong Value => __value;
    private nlink_t(ulong value) => __value = value;
}

public partial struct blksize_t
{
    private long __value;
    internal long Value => __value;
    private blksize_t(long value) => __value = value;
}
