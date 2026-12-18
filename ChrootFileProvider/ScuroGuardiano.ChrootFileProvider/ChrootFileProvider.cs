using System.Diagnostics;
using System.Text;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Primitives;
using Microsoft.Win32.SafeHandles;
using ScuroGuardiano.ChrootFileProvider.Internal;
using ScuroGuardiano.LibC;
using static ScuroGuardiano.LibC.LibC;

namespace ScuroGuardiano.ChrootFileProvider;

/// <summary>
/// Linux-only file provider that uses `openat2` syscall to force path traversal protection at the kernel level!
/// <remarks>
/// <para>
/// Currently only <see cref="IFileProvider.GetFileInfo"/> is implemented, so it will only work in <c>.UseStaticFiles</c> middleware.
/// </para>
/// <para>
/// Maybe in future version <see cref="IFileProvider.GetDirectoryContents"/> will be implemented.
/// There are no plans to implement <see cref="IFileProvider.Watch"/> at all.
/// </para>
/// </remarks>
/// </summary>
public closed class ChrootFileProvider : IFileProvider, IDisposable
{
    /// <summary>
    /// Creates file provider with provided root directory path and strategy.
    /// </summary>
    /// <param name="rootDirectory">Root directory. If provided as a relative path it will be resolved against current working directory</param>
    /// <param name="strategy">Strategy determining when to resolve root dir. Refer to <see cref="ChrootRootDirectoryStrategy"/> documentation for more details</param>
    /// <returns></returns>
    /// <exception cref="ArgumentOutOfRangeException">Provider stategy is out of  <see cref="ChrootRootDirectoryStrategy"/> enum's range</exception>
    [Obsolete("Use ChrootFileProvider.Create(string, ChrootFileProviderOptions) instead)")]
    public static ChrootFileProvider Create(string rootDirectory, ChrootRootDirectoryStrategy strategy = ChrootRootDirectoryStrategy.ResolveAtOperation)
    {
        return strategy switch
        {
            ChrootRootDirectoryStrategy.ResolveAtOperation
                => new ChrootFileProviderDirFdLifetimePerOperation(rootDirectory)
                {
                    Options = ReadonlyOptions.Default
                },

            ChrootRootDirectoryStrategy.ResolveOncePerInstance
                => new ChrootFileProviderDirFdLifetimePerInstance(rootDirectory)
                {
                    Options = ReadonlyOptions.Default
                },

            _ => throw new ArgumentOutOfRangeException(nameof(strategy), strategy, null)
        };
    }

    public static ChrootFileProvider Create(string rootDirectory)
        => Create(rootDirectory, ReadonlyOptions.Default);

    public static ChrootFileProvider Create(string rootDirectory, ChrootFileProviderOptions options)
        => Create(rootDirectory, new ReadonlyOptions(options));

    private static ChrootFileProvider Create(string rootDirectory, ReadonlyOptions options)
    {
        return options.Strategy switch
        {
            ChrootRootDirectoryStrategy.ResolveAtOperation
                => new ChrootFileProviderDirFdLifetimePerOperation(rootDirectory)
                {
                    Options = options
                },

            ChrootRootDirectoryStrategy.ResolveOncePerInstance
                => new ChrootFileProviderDirFdLifetimePerInstance(rootDirectory)
                {
                    Options = options
                },

            _ => throw new ArgumentOutOfRangeException(nameof(options.Strategy), options.Strategy, null)
        };
    }

    public IDirectoryContents GetDirectoryContents(string subpath) => throw new NotSupportedException();

    public abstract IFileInfo GetFileInfo(string subpath);

    public IChangeToken Watch(string filter)
    {
        return NullChangeToken.Singleton;
    }

    public abstract void Dispose();

    private static IFileInfo HandleError(int errorCode, string subpath)
    {
        // Clanker (Claude) wrote wrapper for a libc in a way that FUCKS ME IN THE ASS
        // and I can't use it in a switch statement or expression in a normal way
        // Thanks fucking clankers, my god
        // TODO: fix this shit after clanker makes changes in LibC wrapper

        if (errorCode == ENOENT || errorCode == ENOTDIR || errorCode == EACCES || errorCode == EPERM)
        {
            return new NotFoundFileInfo(subpath);
        }

        if (errorCode == ENAMETOOLONG)
        {
            // Alright, here we also return not found file info, the reason is that this method will
            // be used against user input. On any invalid path sent by them we want always to return
            // them 404.
            return new NotFoundFileInfo(subpath);
        }

        if (errorCode == ENXIO || errorCode == ELOOP || errorCode == EXDEV)
        {
            // File at given path was either device, magic link or looped symbolic link
            return new NotFoundFileInfo(subpath);
        }

        ErrnoToException.ThrowErrnoException(errorCode);
        throw new UnreachableException();
    }

    private protected ReadonlyOptions Options { get; init; } = null!;

    private protected bool ValidateSubpath(string subpath)
        => !(string.IsNullOrWhiteSpace(subpath) || subpath.Contains('\0'));

    private protected IFileInfo GetFileInfoCore(SafeFileHandle rootDirHandle, string subpath)
    {
        var subpathBytes = new byte[Encoding.UTF8.GetByteCount(subpath) + 1];
        var encoded = Encoding.UTF8.GetBytes(subpath, subpathBytes);
        subpathBytes[encoded] = 0;

        open_how how = new open_how
        {
            flags = (uint)(O_PATH | O_CLOEXEC),
            resolve = RESOLVE_IN_ROOT | RESOLVE_NO_MAGICLINKS | RESOLVE_NO_XDEV
        };

        int fileFd = rootDirHandle.UnsafeOpenAt2(subpathBytes, how);
        try
        {
            if (fileFd < 0)
            {
                return HandleError(-fileFd, subpath);
            }

            unsafe
            {
                byte zero = 0; // empty path xd
                statx fileStats = new statx();
                var ret = statx(fileFd, &zero, AT_EMPTY_PATH, STATX_TYPE | STATX_MTIME | STATX_SIZE, &fileStats);

                var error = errno; // next function call can change errno

                if (ret < 0)
                {
                    return HandleError(error, subpath);
                }

                if ((fileStats.stx_mode & S_IFMT) != S_IFREG)
                {
                    return new NotFoundFileInfo(subpath);
                }

                return CreateFileInfoCore(subpath, subpathBytes, ref fileStats);
            }
        }
        finally
        {
            if (fileFd >= 0)
            {
                close(fileFd);
            }
        }
    }

    private protected abstract IFileInfo CreateFileInfoCore(string subPath, byte[] subpathBytes, ref readonly statx fileStats);

    private protected string ValidateAndNormalizeRootPath(string rootPath)
    {
        // In theory empty path should point to PWD buuut developer can just pass '.'
        if (string.IsNullOrWhiteSpace(rootPath) || rootPath.Contains('\0'))
        {
            throw new ArgumentException("Path is invalid", nameof(rootPath));
        }

        return Path.GetFullPath(rootPath);
    }
}
