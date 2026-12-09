namespace ScuroGuardiano.LibC;

public static partial class LibC
{
    public static int SYS_io_destroy => 244;
    public static int SYS_io_getevents => 245;
    public static int SYS_io_setup => 243;
    public static int SYS_io_submit => 246;
    // not on this architecture: memfd_secret() fails with ENOSYS
    public static int SYS_memfd_secret => -1;
}
