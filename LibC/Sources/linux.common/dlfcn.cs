// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;

namespace ScuroGuardiano.LibC;

public unsafe struct Dl_info
{
    public byte* dli_fname { get; set; }
    public void* dli_fbase { get; set; }
    public byte* dli_sname { get; set; }
    public void* dli_saddr { get; set; }
}

public static unsafe partial class LibC
{
    public static int RTLD_LAZY => 1;
    public static int RTLD_NOW => 2;
    public static int RTLD_NOLOAD => 4;
    public static int RTLD_NODELETE => 4096;
    public static int RTLD_GLOBAL => 256;
    public static int RTLD_LOCAL => 0;

    public static void* RTLD_NEXT => ((void*)-1);
    public static void* RTLD_DEFAULT => ((void*)0);

    [LibraryImport(libdl)]
    public static partial int dlclose(void* handle);
    [LibraryImport(libdl)]
    public static partial byte* dlerror();
    [LibraryImport(libdl)]
    public static partial void* dlopen(byte* filename, int flags);
    [LibraryImport(libdl)]
    public static partial void* dlsym(void* handle, byte* symbol);
    [LibraryImport(libdl)]
    public static partial void* dlvsym(void* handle, byte* symbol, byte* version);
    [LibraryImport(libdl)]
    public static partial int dladdr(void* addr, Dl_info* info);
    [LibraryImport(libdl)]
    public static partial int dlinfo(void* handle, int request, void* info);
}
