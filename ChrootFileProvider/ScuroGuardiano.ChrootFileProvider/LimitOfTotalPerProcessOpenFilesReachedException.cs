namespace ScuroGuardiano.ChrootFileProvider;

/// <summary>
/// Thrown when <c>openat2</c> syscall returns EMFILE error. Refer to <c>open(2)</c> man page for details if
/// name of this class isn't explanatory enought ^^
/// </summary>
public sealed class LimitOfTotalPerProcessOpenFilesReachedException : IOException
{
    internal LimitOfTotalPerProcessOpenFilesReachedException()
        : base("EMFILE: The per-process limit on the number of open file descriptors has been reached. We forgot to dispose file handles???") {}
}
