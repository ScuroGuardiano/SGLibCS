using Microsoft.Extensions.FileProviders;

namespace ScuroGuardiano.ChrootFileProvider;

/// <summary>
/// <para>
/// Chooses when to resolve root directory of <see cref="ChrootFileProvider"/>
/// </para>
/// <para>
/// Default value is: <see cref="ResolveAtOperation"/> as it feels more intuitive.
/// </para>
/// </summary>
public enum ChrootRootDirectoryStrategy
{
    /// <summary>
    /// <para>
    /// Root directory will be opened before every <see cref="ChrootFileProvider"/> and <see cref="IFileInfo.CreateReadStream"/>
    /// operation.
    /// </para>
    /// <para>
    /// This means that when you move or rename your folder, it will no longer resolve files from it.
    /// </para>
    /// </summary>
    ResolveAtOperation,

    /// <summary>
    /// <para>
    /// Root directory will be opened in the constructor and kept for the lifetime of an instance.
    /// </para>
    /// <para>
    /// File descriptor of directory works like a pointer to it. It will point to the same directory
    /// even if you change it's name or move it, for the lifetime of an instance.
    /// That means if you register use <see cref="ChrootFileProvider"/> in `UseStaticFiles` middleware,
    /// it will point to the same directory for a lifetime of an application.
    /// </para>
    /// <para>
    /// For example, you set your root directory as <c>/srv/static</c> and start your application.
    /// Then, when application is still alive, you rename directory to <c>/srv/static.old</c>
    /// and create new directory <c>/srv/static</c>, <see cref="ChrootFileProvider"/> will
    /// resolve files at <c>/srv/static.old</c> and not on new <c>/srv/static</c> dir.
    /// </para>
    /// <para>
    /// Depending on your desire outcome this may or not be useful to you.
    /// It also reduces amount of syscalls made during operations.
    /// </para>
    /// </summary>
    ResolveOncePerInstance
}
