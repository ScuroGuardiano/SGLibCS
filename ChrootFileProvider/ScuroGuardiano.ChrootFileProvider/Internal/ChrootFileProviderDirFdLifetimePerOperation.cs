using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.FileProviders;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal class ChrootFileProviderDirFdLifetimePerOperation : ChrootFileProvider
{
    private readonly byte[] _rootDirPathBytes;
    private bool _disposed;

    public ChrootFileProviderDirFdLifetimePerOperation(string rootPath, ReadonlyOptions options, TinCanOpener fileOpener)
        : base(options, fileOpener)
    {
        var fullRootPath = ValidateAndNormalizeRootPath(rootPath);

        var pathBytes = new byte[Encoding.UTF8.GetByteCount(fullRootPath) + 1];
        var encoded = Encoding.UTF8.GetBytes(fullRootPath, pathBytes);
        pathBytes[encoded] = 0;

        _rootDirPathBytes = pathBytes;

        // To match the behaviour of provider with lifetime per instance.
        // Open will throw if dir does not exists, failing in constructor.
        // Why this way? Coz I am lazy!
        var how = Options.CreateOpenHowForRootDirectory();
        using var rootDirHandle = FileOpener.OpenAtCwd(_rootDirPathBytes, in how);
    }

    public override IFileInfo GetFileInfo(string subpath)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
        if (!ValidateSubpathAndConvertToNullTerminatedByteArray(subpath, out var subpathBytes))
        {
            // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
            return new NotFoundFileInfo(subpath ?? string.Empty);
        }

        var how = Options.CreateOpenHowForRootDirectory();
        if (FileOpener.TryOpenAtCwd(_rootDirPathBytes, how, out SafeFileHandle? handle, out var error))
        {
            using var rootDirHandle = handle;
            return GetFileInfoCore(rootDirHandle, subpath, subpathBytes);
        }

        if (error == ENOENT || error == ENOTDIR || error == EPERM || error == EACCES || error == ELOOP)
        {
            return new NotFoundFileInfo(subpath ?? string.Empty);
        }

        ErrnoToException.ThrowErrnoException(error);
        throw new UnreachableException();
    }

    private protected override IFileInfo CreateFileInfoCore(string subPath, byte[] subpathBytes, ref readonly statx fileStats)
    {
        return new ChrootFileInfoDirFdLifetimePerOperation(_rootDirPathBytes, subPath, subpathBytes, in fileStats)
        {
            Options = Options,
            FileOpener = FileOpener
        };
    }

    public override void Dispose()
    {
        Volatile.Write(ref _disposed, true);
    }
}
