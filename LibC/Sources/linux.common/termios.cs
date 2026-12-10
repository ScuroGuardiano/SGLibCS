// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Runtime.InteropServices;
using static ScuroGuardiano.LibC.LibraryNames;
using tcflag_t = System.UInt32;
using cc_t = System.Byte;
using speed_t = System.UInt32;

namespace ScuroGuardiano.LibC;

public unsafe struct termios
{
    private const int NCCS = 32; // note: 16 on powerpc/powerpc64

    public tcflag_t c_iflag;
    public tcflag_t c_oflag;
    public tcflag_t c_cflag;
    public tcflag_t c_lflag;
    public cc_t c_line;
    public fixed cc_t c_cc[NCCS];
    private speed_t __c_ispeed;
    private speed_t __c_ospeed;
}

public static unsafe partial class LibC
{
    [LibraryImport(libc)]
    public static partial speed_t cfgetospeed(termios* p);
    [LibraryImport(libc)]
    public static partial speed_t cfgetispeed(termios* p);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int cfsetospeed(termios* p, speed_t speed);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int cfsetispeed(termios* p, speed_t speed);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int tcgetattr(int fd, termios* p);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int tcsetattr(int fd, int optional_actions, termios* p);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int tcsendbreak(int fd, int duration);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int tcdrain(int fd);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int tcflush(int fd, int queue_selector);
    [LibraryImport(libc, SetLastError = true)]
    public static partial int tcflow(int fd, int action);
    [LibraryImport(libc, SetLastError = true)]
    public static partial pid_t tcgetsid(int fd);

    // glibc 2.42 changed what a speed_t holds. Before it, B9600 was the CBAUD code 13 and
    // cfgetospeed/cfsetospeed took and returned such codes. Since 2.42 a speed_t is the baud rate
    // itself (B9600 == 9600) and cf{get,set}{i,o}speed are new GLIBC_2.42 symbols; the old ones are
    // kept only as compat symbols for programs linked against older glibc. P/Invoke resolves a
    // symbol without a version, so it always gets the default one: the new functions on glibc
    // >= 2.42. Passing them a CBAUD code does not fail, it asks for that many baud (13 for
    // B9600). So the B* constants follow the glibc the process runs on, like they do in C.
    // (B9600 == 9600 tells which one it is.)
    // termios.c_cflag & CBAUD still holds CBAUD codes on every glibc: that is the kernel's field.

    private static uint Speed(uint baud) => TermiosSpeed.IsBaudRate ? baud : TermiosSpeed.ToCbaud(baud);

    // No SetLastError: probing must not overwrite the errno a caller has yet to read.
    [LibraryImport(libc, EntryPoint = "cfsetospeed")]
    private static partial int cfsetospeed_probe(termios* p, speed_t speed);

    private static class TermiosSpeed
    {
        public static readonly bool IsBaudRate = Probe();

        // The old cfsetospeed fails with EINVAL for 9600, which is not a CBAUD code (the codes stop
        // at 0x100f); the new one accepts any baud rate.
        private static bool Probe()
        {
            termios t = default;
            return cfsetospeed_probe(&t, 9600) == 0;
        }

        // The CBAUD codes of asm-generic/termbits.h, which glibc used for speed_t before 2.42.
        public static uint ToCbaud(uint baud) => baud switch
        {
            50 => 1,
            75 => 2,
            110 => 3,
            134 => 4,
            150 => 5,
            200 => 6,
            300 => 7,
            600 => 8,
            1200 => 9,
            1800 => 10,
            2400 => 11,
            4800 => 12,
            9600 => 13,
            19200 => 14,
            38400 => 15,
            57600 => 0x1001,
            115200 => 0x1002,
            230400 => 0x1003,
            460800 => 0x1004,
            500000 => 0x1005,
            576000 => 0x1006,
            921600 => 0x1007,
            1000000 => 0x1008,
            1152000 => 0x1009,
            1500000 => 0x100a,
            2000000 => 0x100b,
            2500000 => 0x100c,
            3000000 => 0x100d,
            3500000 => 0x100e,
            4000000 => 0x100f,
            _ => throw new ArgumentOutOfRangeException(nameof(baud)),
        };
    }

    public static byte VINTR    =>  0;
    public static byte VQUIT    =>  1;
    public static byte VERASE   =>  2;
    public static byte VKILL    =>  3;
    public static byte VEOF     =>  4;
    public static int VTIME    =>  5;
    public static int VMIN     =>  6;
    public static byte VSWTC    =>  7;
    public static byte VSTART   =>  8;
    public static byte VSTOP    =>  9;
    public static byte VSUSP    => 10;
    public static byte VEOL     => 11;
    public static byte VREPRINT => 12;
    public static byte VDISCARD => 13;
    public static byte VWERASE  => 14;
    public static byte VLNEXT   => 15;
    public static byte VEOL2    => 16;

    public static uint IGNBRK  => 1;

    public static uint TCOOFF => 0;
    public static uint TCOON  => 1;
    public static uint TCIOFF => 2;
    public static uint TCION  => 3;

    public static uint TCIFLUSH  => 0;
    public static uint TCOFLUSH  => 1;
    public static uint TCIOFLUSH => 2;
    public static uint TCSANOW   => 0;
    public static uint TCSADRAIN => 1;
    public static uint TCSAFLUSH => 2;

    public static uint BRKINT => 2;
    public static uint IGNPAR => 4;
    public static uint PARMRK => 8;
    public static uint INPCK => 16;
    public static uint ISTRIP => 32;
    public static uint INLCR => 64;
    public static uint IGNCR => 128;
    public static uint ICRNL => 256;
    public static uint IUCLC => 512;
    public static uint IXON => 1024;
    public static uint IXANY => 2048;
    public static uint IXOFF => 4096;
    public static uint IMAXBEL => 8192;
    public static uint IUTF8 => 16384;
    public static uint OPOST => 1;
    public static uint OLCUC => 2;
    public static uint ONLCR => 4;
    public static uint OCRNL => 8;
    public static uint ONOCR => 16;
    public static uint ONLRET => 32;
    public static uint OFILL => 64;
    public static uint OFDEL => 128;
    public static uint NLDLY => 256;
    public static uint NL0 => 0;
    public static uint NL1 => 256;
    public static uint CRDLY => 1536;
    public static uint CR0 => 0;
    public static uint CR1 => 512;
    public static uint CR2 => 1024;
    public static uint CR3 => 1536;
    public static uint TABDLY => 6144;
    public static uint TAB0 => 0;
    public static uint TAB1 => 2048;
    public static uint TAB2 => 4096;
    public static uint TAB3 => 6144;
    public static uint BSDLY => 8192;
    public static uint BS0 => 0;
    public static uint BS1 => 8192;
    public static uint FFDLY => 32768;
    public static uint FF0 => 0;
    public static uint FF1 => 32768;
    public static uint VTDLY => 16384;
    public static uint VT0 => 0;
    public static uint VT1 => 16384;
    public static uint B0 => 0;
    public static uint B50 => Speed(50);
    public static uint B75 => Speed(75);
    public static uint B110 => Speed(110);
    public static uint B134 => Speed(134);
    public static uint B150 => Speed(150);
    public static uint B200 => Speed(200);
    public static uint B300 => Speed(300);
    public static uint B600 => Speed(600);
    public static uint B1200 => Speed(1200);
    public static uint B1800 => Speed(1800);
    public static uint B2400 => Speed(2400);
    public static uint B4800 => Speed(4800);
    public static uint B9600 => Speed(9600);
    public static uint B19200 => Speed(19200);
    public static uint B38400 => Speed(38400);
    public static uint B57600 => Speed(57600);
    public static uint B115200 => Speed(115200);
    public static uint B230400 => Speed(230400);
    public static uint B460800 => Speed(460800);
    public static uint B500000 => Speed(500000);
    public static uint B576000 => Speed(576000);
    public static uint B921600 => Speed(921600);
    public static uint B1000000 => Speed(1000000);
    public static uint B1152000 => Speed(1152000);
    public static uint B1500000 => Speed(1500000);
    public static uint B2000000 => Speed(2000000);
    public static uint B2500000 => Speed(2500000);
    public static uint B3000000 => Speed(3000000);
    public static uint B3500000 => Speed(3500000);
    public static uint B4000000 => Speed(4000000);
    public static uint CSIZE => 48;
    public static uint CS5 => 0;
    public static uint CS6 => 16;
    public static uint CS7 => 32;
    public static uint CS8 => 48;
    public static uint CSTOPB => 64;
    public static uint CREAD => 128;
    public static uint PARENB => 256;
    public static uint PARODD => 512;
    public static uint HUPCL => 1024;
    public static uint CLOCAL => 2048;
    public static uint ISIG => 1;
    public static uint ICANON => 2;
    public static uint ECHO => 8;
    public static uint ECHOE => 16;
    public static uint ECHOK => 32;
    public static uint ECHONL => 64;
    public static uint NOFLSH => 128;
    public static uint TOSTOP => 256;
    public static uint IEXTEN => 32768;
    public static uint EXTA => B19200;
    public static uint EXTB => B38400;
    public static uint CBAUD => 4111;
    public static uint CBAUDEX => 4096;
    public static uint CIBAUD => 269418496;
    public static uint CMSPAR => 1073741824;
    public static uint CRTSCTS => 2147483648;
    public static uint XCASE => 4;
    public static uint ECHOCTL => 512;
    public static uint ECHOPRT => 1024;
    public static uint ECHOKE => 2048;
    public static uint FLUSHO => 4096;
    public static uint PENDIN => 16384;
    public static uint EXTPROC => 65536;
    public static uint XTABS => 6144;
}
