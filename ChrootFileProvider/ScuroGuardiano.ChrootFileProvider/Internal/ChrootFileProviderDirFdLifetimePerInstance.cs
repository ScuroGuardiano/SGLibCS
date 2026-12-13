using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Extensions.FileProviders;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal class ChrootFileProviderDirFdLifetimePerInstance : ChrootFileProvider
{
    private readonly SafeFileHandle _rootDirHandle;
    private bool _disposed = false;

    public ChrootFileProviderDirFdLifetimePerInstance(string rootPath)
    {
        var rootPathBytes = new byte[Encoding.UTF8.GetByteCount(rootPath) + 1];
        var encoded = Encoding.UTF8.GetBytes(rootPath, rootPathBytes);
        rootPathBytes[encoded] = 0;

        unsafe
        {
            fixed (byte* rootPathPtr = rootPathBytes)
            {
                var dirFd = open(rootPathPtr, O_DIRECTORY | O_CLOEXEC | O_PATH);
                if (dirFd < 0)
                {
                    ThrowError(errno);
                }

                _rootDirHandle = new SafeFileHandle(dirFd, true);
            }
        }
    }

    public override IDirectoryContents GetDirectoryContents(string subpath)
    {
        // ReSharper disable once ConditionIsAlwaysTrueOrFalseAccordingToNullableAPIContract
        if (subpath is null || subpath.Contains('\0'))
        {
            throw new ArgumentException("Path is invalid",  nameof(subpath));
        }

        throw new NotImplementedException();
    }

    public override IFileInfo GetFileInfo(string subpath)
    {
        if (string.IsNullOrWhiteSpace(subpath) || subpath.Contains('\0'))
        {
            return new NotFoundFileInfo(subpath ?? string.Empty);
        }

        var subpathBytes = new byte[Encoding.UTF8.GetByteCount(subpath) + 1];
        var encoded = Encoding.UTF8.GetBytes(subpath, subpathBytes);
        subpathBytes[encoded] = 0;

        open_how how = new open_how
        {
            flags = (uint)(O_PATH | O_CLOEXEC),
            resolve = RESOLVE_IN_ROOT | RESOLVE_NO_MAGICLINKS | RESOLVE_NO_XDEV
        };

        unsafe
        {
            fixed (byte* subpathPtr = subpathBytes)
            {
                int fileFd;
                bool refIncrementSuccess = false;
                try
                {
                    _rootDirHandle.DangerousAddRef(ref refIncrementSuccess);

                    if (!refIncrementSuccess)
                    {
                        throw new IOException("Invalid rootdir handle");
                    }

                    var rootDirFd = (int)_rootDirHandle.DangerousGetHandle();
                    fileFd = openat2(rootDirFd, subpathPtr, &how, sizeof(open_how));

                    for (int i = 0; i < 3 && fileFd < 0 && (errno == EAGAIN || errno == EINTR); i++)
                    {
                        fileFd = openat2(rootDirFd, subpathPtr, &how, sizeof(open_how));
                    }
                }
                finally
                {
                    if (refIncrementSuccess)
                    {
                        _rootDirHandle.DangerousRelease();
                    }
                }

                if (fileFd < 0)
                {
                    return HandleError(errno);
                }

                byte zero = 0; // empty path xd
                statx fileStats = new statx();
                var ret = statx(fileFd, &zero, AT_EMPTY_PATH, STATX_TYPE | STATX_MTIME | STATX_SIZE, &fileStats);
                var error = errno; // next function call can change errno
                close(fileFd);

                if (ret < 0)
                {
                    return HandleError(error);
                }

                if ((fileStats.stx_mode & S_IFMT) != S_IFREG)
                {
                    return new NotFoundFileInfo(subpath);
                }

                return new ChrootFileInfoDirFdLifetimePerInstance(_rootDirHandle, subpath, subpathBytes, in fileStats);
            }
        }
    }

    public override void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true))
        {
            return;
        }

        _rootDirHandle.Dispose();
    }
}
