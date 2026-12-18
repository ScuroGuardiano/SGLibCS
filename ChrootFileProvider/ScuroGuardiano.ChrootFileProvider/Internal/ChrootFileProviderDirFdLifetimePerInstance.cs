using Microsoft.Extensions.FileProviders;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal class ChrootFileProviderDirFdLifetimePerInstance : ChrootFileProvider
{
    private readonly SafeFileHandle _rootDirHandle;
    private bool _disposed;

    public ChrootFileProviderDirFdLifetimePerInstance(string rootPath)
    {
        var fullPath = ValidateAndNormalizeRootPath(rootPath);
        _rootDirHandle = SafeFileHandle.Open(fullPath, O_DIRECTORY | O_CLOEXEC | O_PATH);
    }

    public override IFileInfo GetFileInfo(string subpath)
    {
        if (!ValidateSubpath(subpath))
        {
            // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
            return new NotFoundFileInfo(subpath ?? string.Empty);
        }

        return GetFileInfoCore(_rootDirHandle, subpath);
    }

    private protected override IFileInfo CreateFileInfoCore(string subPath, byte[] subpathBytes, ref readonly statx fileStats)
        => new ChrootFileInfoDirFdLifetimePerInstance(_rootDirHandle, subPath, subpathBytes, in fileStats);

    public override void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, true))
        {
            return;
        }

        _rootDirHandle.Dispose();
    }
}
