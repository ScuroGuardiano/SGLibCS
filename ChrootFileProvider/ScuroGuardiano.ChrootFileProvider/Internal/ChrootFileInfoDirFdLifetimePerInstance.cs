using Microsoft.Extensions.FileProviders;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal class ChrootFileInfoDirFdLifetimePerInstance : IFileInfo
{
    private readonly SafeFileHandle _rootDirHandle;
    private readonly byte[] _subpathBytes;

    public ChrootFileInfoDirFdLifetimePerInstance(SafeFileHandle rootDirHandle,
        string subPath,
        byte[] subpathBytes,
        ref readonly statx fileStats)
    {
        _rootDirHandle = rootDirHandle;
        _subpathBytes = subpathBytes;

        Exists = true;
        IsDirectory = (fileStats.stx_mode &  S_IFMT ) == S_IFDIR;
        Length = (long)fileStats.stx_size;
        Name = Path.GetFileName(subPath);
        LastModified = fileStats.stx_mtime.ToDateTimeOffset();
    }


    public Stream CreateReadStream()
    {
        open_how how = new open_how
        {
            flags = (uint)(O_RDONLY | O_CLOEXEC | O_NONBLOCK),
            resolve = RESOLVE_IN_ROOT | RESOLVE_NO_MAGICLINKS | RESOLVE_NO_XDEV
        };

        unsafe
        {
            fixed (byte* subpathPtr = _subpathBytes)
            {
                var fileFd = openat2((int)_rootDirHandle.DangerousGetHandle(), subpathPtr, &how, sizeof(open_how));

                for (int i = 0; i < 3 && fileFd < 0 && (errno == EAGAIN || errno == EINTR); i++)
                {
                    fileFd = openat2((int)_rootDirHandle.DangerousGetHandle(), subpathPtr, &how, sizeof(open_how));
                }

                if (fileFd < 0)
                {
                    ChrootFileProvider.ThrowError(errno);
                }

                var handle = new SafeFileHandle(fileFd, true);
                if (handle.Type != FileHandleType.RegularFile)
                {
                    throw new FileNotFoundException();
                }

                return new FileStream(handle, FileAccess.Read);
            }
        }
    }

    public bool Exists { get; }
    public bool IsDirectory { get; }
    public DateTimeOffset LastModified { get; }
    public long Length { get; }
    public string Name { get; }
    public string? PhysicalPath { get; } = null;
}
