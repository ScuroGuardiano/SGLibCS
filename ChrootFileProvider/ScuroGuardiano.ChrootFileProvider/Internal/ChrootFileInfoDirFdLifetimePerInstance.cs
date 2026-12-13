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
        Length = IsDirectory ? -1 : (long)fileStats.stx_size;
        Name = Path.GetFileName(Path.TrimEndingDirectorySeparator(subPath));
        LastModified = fileStats.stx_mtime.ToDateTimeOffset();
    }


    public Stream CreateReadStream()
    {
        if (IsDirectory)
        {
            throw new InvalidOperationException();
        }

        open_how how = new open_how
        {
            flags = (uint)(O_RDONLY | O_CLOEXEC | O_NONBLOCK),
            resolve = RESOLVE_IN_ROOT | RESOLVE_NO_MAGICLINKS | RESOLVE_NO_XDEV
        };

        var fileHandle = _rootDirHandle.OpenAt2(_subpathBytes, how);

        try
        {
            if (fileHandle.Type != FileHandleType.RegularFile)
            {
                throw new FileNotFoundException();
            }
            return new FileStream(fileHandle, FileAccess.Read);
        }
        catch
        {
            fileHandle.Dispose();
            throw;
        }
    }

    public bool Exists { get; }
    public bool IsDirectory { get; }
    public DateTimeOffset LastModified { get; }
    public long Length { get; }
    public string Name { get; }
    public string? PhysicalPath { get; } = null;
}
