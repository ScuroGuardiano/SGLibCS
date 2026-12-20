namespace ScuroGuardiano.ChrootFileProvider;

/// <summary>
/// Thrown when <c>openat2</c> syscall returns ENFILE error. Refer to <c>open(2)</c> man page for details if
/// name of this class isn't explanatory enought ^^
/// </summary>
public sealed class LimitOfTotalSystemWideOpenFilesReachedException : IOException
{
    internal LimitOfTotalSystemWideOpenFilesReachedException()
        : base("ENFILE: The system-wide limit on the total number of open files has been reached. We forgot to dispose file handles???") { }
}
