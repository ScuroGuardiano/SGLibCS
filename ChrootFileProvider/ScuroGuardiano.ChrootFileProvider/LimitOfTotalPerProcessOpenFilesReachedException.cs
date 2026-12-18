namespace ScuroGuardiano.ChrootFileProvider;

public sealed class LimitOfTotalPerProcessOpenFilesReachedException : IOException
{
    internal LimitOfTotalPerProcessOpenFilesReachedException()
        : base("The per-process limit on the number of open file descriptors has been reached. We forgot to dispose file handles???") {}
}