using Microsoft.Extensions.FileProviders;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal class ChrootFileProviderDirFdLifetimePerInstance : ChrootFileProvider
{
    private readonly SafeFileHandle _rootDirHandle;
    private bool _disposed;

    public ChrootFileProviderDirFdLifetimePerInstance(string rootPath, ReadonlyOptions options, TinCanOpener fileOpener)
        : base(options, fileOpener)
    {
        var fullPath = ValidateAndNormalizeRootPath(rootPath);
        var how = Options.CreateOpenHowForRootDirectory();
        _rootDirHandle = FileOpener.OpenAtCwd(fullPath.ToNullTerminatedUTF8ByteArray(), in how);
    }

    public override IFileInfo GetFileInfo(string subpath)
    {
        ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed), this);
        if (!ValidateSubpathAndConvertToNullTerminatedByteArray(subpath, out var subpathBytes))
        {
            // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
            return new NotFoundFileInfo(subpath ?? string.Empty);
        }

        return GetFileInfoCore(_rootDirHandle, subpath, subpathBytes);
    }

    private protected override IFileInfo CreateFileInfoCore(string subPath, byte[] subpathBytes, ref readonly statx fileStats)
    {
        return new ChrootFileInfoDirFdLifetimePerInstance(_rootDirHandle, subPath, subpathBytes, in fileStats)
        {
            Options =  Options,
            FileOpener = FileOpener,
        };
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
