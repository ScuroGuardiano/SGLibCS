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

    internal required TinCanOpener FileOpener { get; init; }
    internal required ReadonlyOptions Options { get; init; }

    private protected Stream CreateReadStreamCore(SafeFileHandle rootDirHandle, byte[] subpathBytes)
    {
        if (IsDirectory)
        {
            throw new InvalidOperationException();
        }

        var fd = FileOpener.UnsafeOpenAt2(rootDirHandle, subpathBytes, Options.CreateOpenHowForFileStream());

        if (fd < 0)
        {
            var err = -fd;
            if (err == EAGAIN && Options.ReturnNotFoundAfterFailedEgainRetries)
            {
                throw new FileNotFoundException();
            }

            ErrnoToException.ThrowErrnoException(-fd);
        }

        // Alright, at this point if my comment isn't outdated we have `O_NONBLOCK` flag set on our file
        // Which breaks seek, so we need to remove it with fcntl syscall
        // Should this syscall fail, file will get closed and exception will be thrown
        RemoveNonBlockFlag(fd);

        SafeFileHandle fileHandle = new(fd, true);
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

    private void RemoveNonBlockFlag(int fd)
    {
        int flags = fcntl(fd, F_GETFL);
        if (flags < 0 || fcntl(fd, F_SETFL, flags & ~O_NONBLOCK) < 0)
        {
            var err = errno;
            close(fd);
            ErrnoToException.ThrowErrnoException(err);
        }
    }
}
