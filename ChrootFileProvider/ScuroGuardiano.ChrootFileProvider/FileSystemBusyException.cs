namespace ScuroGuardiano.ChrootFileProvider;

public sealed class FileSystemBusyException : IOException
{
    internal  FileSystemBusyException()
        : base("File system is currently busy and can't provide requested file, try again later.")
    {}
}