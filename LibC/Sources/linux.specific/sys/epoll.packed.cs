// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace ScuroGuardiano.LibC;

[StructLayout(LayoutKind.Explicit, Pack = 4)]
public struct epoll_event
{
    [FieldOffset(0)]
    public int events;
    [FieldOffset(4)]
    public epoll_data_t data;
}
