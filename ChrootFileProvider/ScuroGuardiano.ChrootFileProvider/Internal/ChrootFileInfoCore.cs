using Microsoft.Extensions.FileProviders;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal closed class ChrootFileInfoCore : IFileInfo
{
    protected ChrootFileInfoCore(string subPath, ref readonly statx fileStats)
    {
        Exists = true;
        IsDirectory = (fileStats.stx_mode & S_IFMT) == S_IFDIR;
        Length = IsDirectory ? -1 : (long)fileStats.stx_size;
        Name = Path.GetFileName(Path.TrimEndingDirectorySeparator(subPath));
        LastModified = fileStats.stx_mtime.ToDateTimeOffset();
    }

    public abstract Stream CreateReadStream();

    public bool Exists { get; }
    public bool IsDirectory { get; }
    public DateTimeOffset LastModified { get; }
    public long Length { get; }
    public string Name { get; }
    public string? PhysicalPath => null;

    private protected Stream CreateReadStreamCore(SafeFileHandle rootDirHandle, byte[] subpathBytes)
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

        var fileHandle = rootDirHandle.OpenAt2(subpathBytes, how);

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
}
