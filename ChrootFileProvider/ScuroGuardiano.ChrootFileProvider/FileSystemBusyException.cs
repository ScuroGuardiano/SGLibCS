namespace ScuroGuardiano.ChrootFileProvider;

/// <summary>
/// <para>
/// Exception thrown when <see cref="ChrootFileProviderOptions.RetriesOnEagain"/> has been reached
/// and syscall still returned <c>EAGAIN</c>.
/// </para>
/// </summary>
/// <seealso cref="ChrootFileProviderOptions.RetriesOnEagain"/>
/// <seealso cref="ChrootFileProviderOptions.ReturnNotFoundAfterFailedEagainRetries"/>
public sealed class FileSystemBusyException : IOException
{
    internal  FileSystemBusyException()
        : base("File system is currently busy and can't provide requested file, try again later.")
    {}
}