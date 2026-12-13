using System.Diagnostics;
using System.Text;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal static class NativeExtensions
{
    extension(ref readonly statx_timestamp ts)
    {
        internal DateTimeOffset ToDateTimeOffset()
        {
            checked
            {
                var millis = ts.tv_sec * 1000 + ts.tv_nsec / 1_000_000;
                var minValue = DateTimeOffset.MinValue.ToUnixTimeMilliseconds();
                var maxValue = DateTimeOffset.MaxValue.ToUnixTimeMilliseconds();
                if (millis < minValue || millis > maxValue)
                {
                    millis = 0;
                }

                return DateTimeOffset.FromUnixTimeMilliseconds(millis);
            }
        }
    }

    extension(SafeFileHandle fileHandle)
    {
        private static unsafe int UnsafeOpenAt2Core(int dirFd, byte* nullTerminatedSubpath, open_how* how,
            int retries = 3)
        {
            var fileFd = openat2(dirFd, nullTerminatedSubpath, how, sizeof(open_how));
            var lastError = errno;

            int i = 0;
            while (fileFd < 0 && (lastError == EINTR || (lastError == EAGAIN && i < retries)))
            {
                i += lastError == EINTR ? 0 : 1;
                fileFd = openat2(dirFd, nullTerminatedSubpath, how, sizeof(open_how));
                lastError = errno;
            }

            if (fileFd < 0)
            {
                return lastError <= 0 ? -EIO : -lastError;
            }
            return fileFd;
        }

        internal static SafeFileHandle Open(string path, int flags, int retries = 3)
        {
            var pathBytes = new byte[Encoding.UTF8.GetByteCount(path) + 1];
            var encoded = Encoding.UTF8.GetBytes(path, pathBytes);
            pathBytes[encoded] = 0;

            return SafeFileHandle.Open(pathBytes, flags, retries);
        }

        internal static unsafe SafeFileHandle Open(ReadOnlySpan<byte> nullTerminatedSubpath, int flags, int retries = 3)
        {
            Debug.Assert(flags >= 0);
            if (nullTerminatedSubpath.IsEmpty || nullTerminatedSubpath[^1] != 0)
            {
                throw new ArgumentException("Subpath is not null terminated", nameof(nullTerminatedSubpath));
            }

            open_how how = new()
            {
                flags = (uint)flags
            };

            fixed (byte* subpathPtr = nullTerminatedSubpath)
            {
                var fd = SafeFileHandle.UnsafeOpenAt2Core(AT_FDCWD, subpathPtr, &how, retries);
                if (fd < 0)
                {
                    ErrnoToException.ThrowErrnoException(-fd);
                }

                return new SafeFileHandle(fd, true);
            }
        }

        /// <summary>
        /// Calls openat2 with retries on EAGAIN or EINTR
        /// </summary>
        /// <param name="nullTerminatedSubpath">UTF-8 byte array with null termination</param>
        /// <param name="how"></param>
        /// <param name="retries">How many times to retry on EAGAIN</param>
        /// <returns>Positive file descriptor or negative error code</returns>
        /// <exception cref="ArgumentException"></exception>
        internal unsafe int UnsafeOpenAt2(ReadOnlySpan<byte> nullTerminatedSubpath, open_how how, int retries = 3)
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
                    fileHandle.DangerousAddRef(ref refIncrementSuccess);
                    int dirFd = fileHandle.DangerousGetHandle().ToInt32();
                    return SafeFileHandle.UnsafeOpenAt2Core(dirFd, subpathPtr, &how, retries);
                }
                finally
                {
                    if (refIncrementSuccess)
                    {
                        fileHandle.DangerousRelease();
                    }
                }
            }
        }

        internal SafeFileHandle OpenAt2(ReadOnlySpan<byte> nullTerminatedSubpath, open_how how, int retries = 3)
        {
            var fd = fileHandle.UnsafeOpenAt2(nullTerminatedSubpath, how, retries);
            if (fd < 0)
            {
                ErrnoToException.ThrowErrnoException(-fd);
            }

            return new SafeFileHandle(fd, true);
        }
    }
}
