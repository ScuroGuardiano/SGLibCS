using System.Text;
using Microsoft.Extensions.FileProviders;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal class ChrootFileProviderDirFdLifetimePerOperation : ChrootFileProvider
{
    private readonly byte[] _rootDirPathBytes;

    public ChrootFileProviderDirFdLifetimePerOperation(string rootPath)
    {
        var fullRootPath = ValidateAndNormalizeRootPath(rootPath);

        var pathBytes = new byte[Encoding.UTF8.GetByteCount(fullRootPath) + 1];
        var encoded = Encoding.UTF8.GetBytes(fullRootPath, pathBytes);
        pathBytes[encoded] = 0;

        _rootDirPathBytes = pathBytes;


        // To match the behaviour of provider with lifetime per instance.
        // Open will throw if dir does not exists, failing in constructor.
        // Why this way? Coz I am lazy!
        using var rootDirHandle = SafeFileHandle.Open(_rootDirPathBytes, O_PATH | O_DIRECTORY | O_CLOEXEC);
    }

    public override IFileInfo GetFileInfo(string subpath)
    {
        if (!ValidateSubpath(subpath))
        {
            // ReSharper disable once NullCoalescingConditionIsAlwaysNotNullAccordingToAPIContract
            return new NotFoundFileInfo(subpath ?? string.Empty);
        }

        using var rootDirHandle = SafeFileHandle.Open(_rootDirPathBytes, O_DIRECTORY | O_CLOEXEC | O_PATH, throwOnNotFound: false);

        if (rootDirHandle is null)
        {
            return new NotFoundFileInfo(subpath);
        }

        return GetFileInfoCore(rootDirHandle, subpath);
    }

    private protected override IFileInfo CreateFileInfoCore(string subPath, byte[] subpathBytes, ref readonly statx fileStats)
        => new ChrootFileInfoDirFdLifetimePerOperation(_rootDirPathBytes, subPath, subpathBytes, in fileStats);

    public override void Dispose()
    { }
}
