using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.ChrootFileProvider.Internal;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;
using statx = ScuroGuardiano.LibC.statx;

namespace ScuroGuardiano.ChrootFileProvider;

public abstract class ChrootFileProvider : IFileProvider, IDisposable
{
    public static ChrootFileProvider Create(string rootDirectory, ChrootRootDirectoryStrategy strategy)
    {
        switch (strategy)
        {
            case ChrootRootDirectoryStrategy.ResolveOncePerInstance:
                return new ChrootFileProviderDirFdLifetimePerInstance(rootDirectory);
            case ChrootRootDirectoryStrategy.ResolveAtOperation:
                throw new NotImplementedException();

            default:
                throw new ArgumentOutOfRangeException(nameof(strategy), strategy, null);
        }
    }

    public abstract IDirectoryContents GetDirectoryContents(string subpath);

    public abstract IFileInfo GetFileInfo(string subpath);

    public IChangeToken Watch(string filter)
    {
        return NullChangeToken.Singleton;
    }

    public abstract void Dispose();

    protected IFileInfo HandleError(int errorCode)
    {
        // Clanker (Claude) wrote wrapper for a libc in a way that FUCKS ME IN THE ASS
        // and I can't use it in a switch statement or expression in a normal way
        // Thanks fucking clankers, my god
        // TODO: fix this shit after clanker makes changes in LibC wrapper

        if (errorCode == EACCES) throw new UnauthorizedAccessException();
        if (errorCode == EPERM) throw new UnauthorizedAccessException();
        if (errorCode == ENOENT) throw new FileNotFoundException();
        if (errorCode == ENOTDIR) throw new DirectoryNotFoundException();
        if (errorCode == ENAMETOOLONG) throw new PathTooLongException();

        throw new IOException($"An error occured: {errorCode} - {Marshal.GetPInvokeErrorMessage(errorCode)}");
    }

    internal static void ThrowError(int errorCode)
    {
        // Clanker (Claude) wrote wrapper for a libc in a way that FUCKS ME IN THE ASS
        // and I can't use it in a switch statement or expression in a normal way
        // Thanks fucking clankers, my god
        // TODO: fix this shit after clanker makes changes in LibC wrapper

        if (errorCode == EACCES) throw new UnauthorizedAccessException();
        if (errorCode == EPERM) throw new UnauthorizedAccessException();
        if (errorCode == ENOENT) throw new FileNotFoundException();
        if (errorCode == ENOTDIR) throw new DirectoryNotFoundException();
        if (errorCode == ENAMETOOLONG) throw new PathTooLongException();

        throw new IOException($"An error occured: {errorCode} - {Marshal.GetPInvokeErrorMessage(errorCode)}");
    }
}
