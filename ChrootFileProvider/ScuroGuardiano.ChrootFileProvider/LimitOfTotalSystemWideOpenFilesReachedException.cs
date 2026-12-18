namespace ScuroGuardiano.ChrootFileProvider;

public sealed class LimitOfTotalSystemWideOpenFilesReachedException : IOException
{
    internal LimitOfTotalSystemWideOpenFilesReachedException()
        : base("ENFILE: The system-wide limit on the total number of open files has been reached. We forgot to dispose file handles???") { }
}
