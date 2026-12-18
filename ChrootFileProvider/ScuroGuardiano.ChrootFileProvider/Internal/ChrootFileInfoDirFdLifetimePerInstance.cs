using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal sealed class ChrootFileInfoDirFdLifetimePerInstance : ChrootFileInfoCore
{
    private readonly SafeFileHandle _rootDirHandle;
    private readonly byte[] _subpathBytes;

    public ChrootFileInfoDirFdLifetimePerInstance(SafeFileHandle rootDirHandle,
        string subPath,
        byte[] subpathBytes,
        ref readonly statx fileStats) : base(subPath, in fileStats)
    {
        _rootDirHandle = rootDirHandle;
        _subpathBytes = subpathBytes;
    }


    public override Stream CreateReadStream() => CreateReadStreamCore(_rootDirHandle, _subpathBytes);
}
