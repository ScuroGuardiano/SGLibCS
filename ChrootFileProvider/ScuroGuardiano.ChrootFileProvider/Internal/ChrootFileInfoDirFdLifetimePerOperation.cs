using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider.Internal;

internal sealed class ChrootFileInfoDirFdLifetimePerOperation : ChrootFileInfoCore
{
    private readonly byte[] _rootDirPathBytes;
    private readonly byte[] _subpathBytes;

    public ChrootFileInfoDirFdLifetimePerOperation(byte[] rootDirPathBytes,
        string subPath,
        byte[] subpathBytes,
        ref readonly statx fileStats) : base(subPath, in fileStats)
    {
        _rootDirPathBytes = rootDirPathBytes;
        _subpathBytes = subpathBytes;
    }

    public override Stream CreateReadStream()
    {
        // Redundant check but I want short circuit, to avoid syscall below if condition is true
        // And I am too lazy to move stuff around
        if (IsDirectory)
        {
            throw new InvalidOperationException();
        }

        var how = Options.CreateOpenHowForRootDirectory();
        using var dirHandle = FileOpener.OpenAtCwd(_rootDirPathBytes, in how);
        return CreateReadStreamCore(dirHandle, _subpathBytes);
    }
}
