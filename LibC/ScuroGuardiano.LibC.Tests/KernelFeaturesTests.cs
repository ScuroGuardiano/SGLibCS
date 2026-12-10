// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Reflection;
using System.Runtime.InteropServices;

namespace ScuroGuardiano.LibC.Tests;

public unsafe class KernelFeaturesTests(ITestOutputHelper output)
{
    [Fact]
    public void EveryProbe_Runs()
    {
        output.WriteLine($"Linux {KernelFeatures.Release}");
        Assert.NotEmpty(KernelFeatures.Release);
        foreach (var property in typeof(KernelFeatures).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            output.WriteLine($"{property.Name}: {property.GetValue(null)}");
        }
    }

    [Fact]
    public void AvailableSyscalls_Work()
    {
        if (KernelFeatures.PidfdOpen)
        {
            var pidfd = LibC.pidfd_open(LibC.getpid(), 0);
            Assert.True(pidfd >= 0, $"pidfd_open: errno {Marshal.GetLastPInvokeError()}");
            Assert.Equal(0, LibC.close(pidfd));
        }

        if (KernelFeatures.Faccessat2)
        {
            fixed (byte* path = "/"u8)
            {
                Assert.Equal(0, LibC.faccessat2(LibC.AT_FDCWD, path, LibC.F_OK, LibC.AT_EACCESS));
            }
        }

        if (KernelFeatures.EpollPwait2)
        {
            var epfd = LibC.epoll_create1(LibC.EPOLL_CLOEXEC);
            var timeout = new __kernel_timespec();
            Assert.Equal(0, LibC.epoll_pwait2(epfd, null, 1, &timeout, null) is var rv && rv < 0 ? Marshal.GetLastPInvokeError() : 0);
            Assert.Equal(0, LibC.close(epfd));
        }

        if (KernelFeatures.IoUring)
        {
            Assert.True(KernelFeatures.IoUringOpSupported(LibC.IORING_OP_NOP));
        }

        Assert.True(LibC.gettid() > 0);
    }

    [Fact]
    public void MissingSyscall_FailsWithENOSYS()
    {
        // syscall number far past the end of every table
        var rv = (int)LibC.syscall(100_000);
        Assert.Equal(-1, rv);
        Assert.Equal(LibC.ENOSYS, Marshal.GetLastPInvokeError());
    }
}
