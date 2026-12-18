using System.Diagnostics.CodeAnalysis;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

/// <summary>
/// Opens files and directories using native API, you can hurt yourself as with using real can opener, so be careful!
/// </summary>
internal sealed class TinCanOpener
{
    private readonly int _retriesOnEgain;
    private readonly TimeSpan _delayBetweenRetries;


    public TinCanOpener(int retriesOnEgain, TimeSpan delayBetweenRetries)
    {
        _retriesOnEgain = retriesOnEgain;
        _delayBetweenRetries = delayBetweenRetries;
    }

    public SafeFileHandle OpenAtCwd(ReadOnlySpan<byte> nullTerminatedPath, ref readonly open_how how)
    {
        if (!TryOpenAtCwd(nullTerminatedPath, how, out var handle,
                out var err))
        {
            ErrnoToException.ThrowErrnoException(err);
        }

        return handle;
    }

    public unsafe bool TryOpenAtCwd(
        ReadOnlySpan<byte> nullTerminatedPath,
        open_how how, // I intentionally copy here to avoid fixing. Struct has only 24 bytes, passing by ref we spare 16 bytes, whatever.
        [NotNullWhen(true)] out SafeFileHandle? handle,
        out int error
    )
    {
        if (nullTerminatedPath.IsEmpty || nullTerminatedPath[^1] != 0)
        {
            throw new ArgumentException("Subpath is not null terminated", nameof(nullTerminatedPath));
        }

        fixed (byte* pathPtr = nullTerminatedPath)
        {
            var fd = UnsafeOpenAt2Core(AT_FDCWD, pathPtr, &how);
            var err = -fd;

            if (fd < 0)
            {
                handle = null;
                error = err;
                return false;
            }

            handle = new SafeFileHandle(fd, true);
            error = 0;
            return true;
        }
    }

    public unsafe int UnsafeOpenAt2(SafeFileHandle dirHandle, ReadOnlySpan<byte> nullTerminatedSubpath, open_how how)
    {
        if (nullTerminatedSubpath.IsEmpty || nullTerminatedSubpath[^1] != 0)
        {
            throw new ArgumentException("Subpath is not null terminated", nameof(nullTerminatedSubpath));
        }

        bool refIncrementSuccess = false;

        fixed (byte* subpathPtr = nullTerminatedSubpath)
        {
            try
            {
                dirHandle.DangerousAddRef(ref refIncrementSuccess);
                int dirFd = dirHandle.DangerousGetHandle().ToInt32();
                return UnsafeOpenAt2Core(dirFd, subpathPtr, &how);
            }
            finally
            {
                if (refIncrementSuccess)
                {
                    dirHandle.DangerousRelease();
                }
            }
        }
    }

    private unsafe int UnsafeOpenAt2Core(int dirFd, byte* nullTerminatedSubpath, open_how* how)
    {
        var fileFd = openat2(dirFd, nullTerminatedSubpath, how, sizeof(open_how));
        var lastError = errno;

        int i = 0;
        while (fileFd < 0 && (lastError == EINTR || (lastError == EAGAIN && i < _retriesOnEgain)))
        {
            i += lastError == EINTR ? 0 : 1;

            if (lastError == EAGAIN)
            {
                Thread.Sleep(_delayBetweenRetries);
            }

            fileFd = openat2(dirFd, nullTerminatedSubpath, how, sizeof(open_how));
            lastError = errno;
        }

        if (fileFd < 0)
        {
            return lastError <= 0 ? -EIO : -lastError;
        }
        return fileFd;
    }
}
