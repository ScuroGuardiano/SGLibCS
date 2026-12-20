using Microsoft.Extensions.FileProviders;

namespace ScuroGuardiano.ChrootFileProvider;

/// <summary>
/// <para>
/// Options for <see cref="ChrootFileProvider"/>.
/// </para>
/// <para>
/// By default they are set to be pretty strict, you may want to loosen some options depending on your
/// environment and threat model.
/// </para>
/// </summary>
public sealed class ChrootFileProviderOptions
{
    /// <summary>
    /// How many times to retry on EGAIN error code. Default: <c>6</c>
    /// </summary>
    public int RetriesOnEagain { get; set; } = 6;

    /// <summary>
    /// Delay between EGAIN retries. Default: <c>1ms</c>
    /// </summary>
    public TimeSpan DelayBetweenRetries { get; set; } = TimeSpan.FromMilliseconds(1);

    /// <summary>
    /// <para>
    /// Whether to return <see cref="NotFoundFileInfo"/> or throw an error when egain persists after retry limit.
    /// Default: <c>true</c>
    /// </para>
    /// <para>
    /// When set to false it throws <see cref="FileSystemBusyException"/>
    /// </para>
    /// </summary>
    /// <remarks>
    /// Why it's true by default? Because in theory this error can be triggered via user input (a lot of <c>..</c> segments
    /// in a path with some rename action anywhere in file system),
    /// which can cause exception and HTTP 500 error code. This gives some clue to the potential script
    /// kiddie who tries to DoS us. Of course returning not found has it's own consequences and it's not solid protection
    /// by any means, so you may want to turn this off and map exception to HTTP 503 code for corectness.
    /// </remarks>
    public bool ReturnNotFoundAfterFailedEagainRetries { get; set; } = true;

    /// <summary>
    /// Strategy determining when to resolve root dir. Default: <see cref="ChrootRootDirectoryStrategy.ResolveAtOperation"/>
    /// Refer to <see cref="ChrootRootDirectoryStrategy"/> documentation for more details
    /// </summary>
    public ChrootRootDirectoryStrategy Strategy { get; set; } = ChrootRootDirectoryStrategy.ResolveAtOperation;

    /// <summary>
    /// <para>
    /// This corresponds to <c>RESOLVE_NO_XDEV</c> flag on resolve method. Default: <c>true</c>
    /// </para>
    /// <para>
    /// You may want to disable it if you use bind mounts inside your root directory or any other mounts and you want
    /// provider to be able to access files from this mounts.
    /// </para>
    /// <para>
    /// From Linux man pages:<br/>
    /// Disallow traversal of mount points during path resolution (including all bind mounts).  Consequently, path must either be on the  same  mount  as
    /// the directory referred to by dirfd, or on the same mount as the current working directory if dirfd is specified as AT_FDCWD.
    /// </para>
    /// <para>
    /// Consult <c>openat2(2)</c> man page for more information.
    /// </para>
    /// </summary>
    public bool DisallowCrossMounts { get; set; } = true;

    /// <summary>
    /// <para>
    /// This corresponds to <c>RESOLVE_NO_SYMLINKS</c> flag on resolve method. Default: <c>false</c>
    /// </para>
    /// <para>
    /// From Linux man pages:<br/>
    /// Disallow resolution of symbolic links during path resolution.  This option implies RESOLVE_NO_MAGICLINKS.
    /// </para>
    /// <para>
    /// If the trailing component (i.e., basename) of path is a symbolic link, how.resolve contains  RESOLVE_NO_SYMLINKS,  and  how.flags  contains  both
    /// O_PATH and O_NOFOLLOW, then an O_PATH file descriptor referencing the symbolic link will be returned.
    /// </para>
    /// <para>
    /// Note  that  the  effect  of the RESOLVE_NO_SYMLINKS flag, which affects the treatment of symbolic links in all of the components of path, differs
    /// from the effect of the O_NOFOLLOW file creation flag (in how.flags), which affects the handling of symbolic links only in the final component  of
    /// path.
    /// </para>
    /// <para>
    /// Consult <c>openat2(2)</c> man page for more information.
    /// </para>
    /// </summary>
    public bool ResolveNoSymlinks { get; set; } = false;

    /// <summary>
    /// <para>
    /// If set to <c>false</c> then <c>O_NOFOLLOW</c> will be added to flags while resolving root directory. Default: <c>false</c>
    /// </para>
    /// <para>
    /// Note that default value disables possibility for root directory to be a symbolic link, which can broke
    /// a lot of integrations. You may want this value to be set to true.
    /// </para>
    /// </summary>
    public bool AllowSymlinkForRootDirectory { get; set; } = false;

    /// <summary>
    /// <para>
    /// Limit on how many <c>..</c> segments can be in a path. Set negative value to disable this. Default: <c>8</c>
    /// </para>
    /// <para>
    /// Why? Linux kernel has to check every <c>/..</c> which can be costly and it makes window for collisions with rename
    /// more likely. Simply DoS protection.
    /// </para>
    /// <para>
    /// If you want to delve deeper into this, you can read this article: https://mustafaerbay.com.tr/en/blog/technology/ilgisiz-bir-yeniden-adlandirma-bes-acisimdan-birini-dusurdu/
    /// </para>
    /// </summary>
    public int MaxDirectoryUpSegments { get; set; } = 8;

    /// <summary>
    /// <para>
    /// Default: true
    /// </para>
    /// <para>
    /// If this is set to true it will return <see cref="NotFoundFileInfo"/> for every file that has any segment
    /// of it's path prefix with dot.
    /// </para>
    /// </summary>
    /// <example>
    /// Example paths that will return not found if this is true:
    /// <ul>
    /// <li><c>.gitignore</c></li>
    /// <li><c>assets/.meta/manifest.json</c></li>
    /// <li><c>../.../xd.txt</c></li>
    /// </ul>
    /// </example>
    /// <remarks>
    /// <para>
    /// This is different that what <c>PhysicalFileProvider</c> does with <c>DotPrefixed</c> exclusion filter,
    /// as that exclusion filter works only for last segment on path. In this case it works if ANY segment is dot prefixed.
    /// </para>
    /// <para>
    /// Note that this is checked via static path analysis in managed code and not part of <c>openat2</c> syscall.
    /// </para>
    /// </remarks>
    public bool ExcludeDotPrefixed { get; set; } = true;

    internal void Validate()
    {
        if (DelayBetweenRetries < TimeSpan.Zero || DelayBetweenRetries > TimeSpan.FromSeconds(1))
        {
            throw new ArgumentOutOfRangeException(nameof(DelayBetweenRetries), DelayBetweenRetries,
                "Delay between retries is out of any reasonable range");
        }

        ArgumentOutOfRangeException.ThrowIfNegative(RetriesOnEagain);
    }
}
