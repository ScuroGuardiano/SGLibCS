// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC;

/// <summary>Argument of <see cref="LibC.setxattrat"/> and <see cref="LibC.getxattrat"/>.</summary>
public struct xattr_args
{
    /// <summary>Address of the value buffer.</summary>
    public ulong value;
    public uint size;
    public uint flags;
}
