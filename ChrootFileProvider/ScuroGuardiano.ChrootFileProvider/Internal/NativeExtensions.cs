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
            const uint nanosecondsPerSecond = (uint)(TimeSpan.TicksPerSecond * TimeSpan.NanosecondsPerTick);

            // Never trust foreing code values! (apparently there is possibility to forge very invalid date in linux filesystems)
            var minValue = DateTimeOffset.MinValue.ToUnixTimeSeconds();
            var maxValue = DateTimeOffset.MaxValue.ToUnixTimeSeconds();
            if (ts.tv_sec < minValue || ts.tv_sec > maxValue)
            {
                return DateTimeOffset.FromUnixTimeSeconds(0);
            }

            var ticks = ts.tv_nsec < nanosecondsPerSecond
                ? ts.tv_nsec / TimeSpan.NanosecondsPerTick
                : 0;

            return DateTimeOffset.FromUnixTimeSeconds(ts.tv_sec).AddTicks(ticks);
        }
    }

    extension(string str)
    {
        public byte[] ToNullTerminatedUTF8ByteArray()
        {
            var bytes = new byte[Encoding.UTF8.GetByteCount(str) + 1];
            var encoded = Encoding.UTF8.GetBytes(str, bytes);
            bytes[encoded] = 0;

            return bytes;
        }
    }

    extension(ReadonlyOptions options)
    {
        internal open_how CreateOpenHowForFileInfo()
        {
            open_how how = new()
            {
                flags = (uint)(O_PATH | O_CLOEXEC),
                resolve = RESOLVE_IN_ROOT | RESOLVE_NO_MAGICLINKS
            };

            if (options.DisallowCrossMounts)
            {
                how.resolve |= RESOLVE_NO_XDEV;
            }

            if (options.ResolveNoSymlinks)
            {
                how.resolve |= RESOLVE_NO_SYMLINKS;
            }

            return how;
        }

        internal open_how CreateOpenHowForRootDirectory()
        {
            open_how how = new()
            {
                flags = (uint)(O_PATH | O_CLOEXEC | O_DIRECTORY),
                resolve = RESOLVE_NO_MAGICLINKS
            };

            if (!options.AllowSymlinkForRootDirectory)
            {
                how.flags |= (uint)O_NOFOLLOW;
            }

            return how;
        }

        internal open_how CreateOpenHowForFileStream()
        {
            open_how how = new()
            {
                flags = (uint)(O_RDONLY | O_CLOEXEC | O_NONBLOCK),
                resolve = RESOLVE_IN_ROOT | RESOLVE_NO_MAGICLINKS
            };

            if (options.DisallowCrossMounts)
            {
                how.resolve |= RESOLVE_NO_XDEV;
            }

            if (options.ResolveNoSymlinks)
            {
                how.resolve |= RESOLVE_NO_SYMLINKS;
            }

            return how;
        }
    }
}
