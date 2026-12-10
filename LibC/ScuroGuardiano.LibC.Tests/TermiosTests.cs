// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.LibC.Tests;

public unsafe class TermiosTests(ITestOutputHelper output)
{
    // c_cflag & CBAUD is the kernel's field: it holds the CBAUD code of asm-generic/termbits.h on
    // every glibc, while a speed_t is the baud rate on glibc >= 2.42 and the same code before.
    public static TheoryData<uint, uint> Speeds => new()
    {
        { 50, 1 },
        { 9600, 13 },
        { 38400, 15 },
        { 57600, 0x1001 },
        { 115200, 0x1002 },
        { 4000000, 0x100f },
    };

    [Theory]
    [MemberData(nameof(Speeds))]
    public void SpeedConstants_SetTheRightBaudRate(uint baud, uint cbaud)
    {
        var speed = (uint)typeof(LibC).GetProperty($"B{baud}")!.GetValue(null)!;
        output.WriteLine($"B{baud} = {speed}");
        Assert.True(speed == baud || speed == cbaud, $"B{baud} is {speed}");

        termios t = default;
        Assert.Equal(0, LibC.cfsetospeed(&t, speed));
        Assert.Equal(0, LibC.cfsetispeed(&t, speed));
        Assert.Equal(cbaud, t.c_cflag & LibC.CBAUD);
        Assert.Equal(speed, LibC.cfgetospeed(&t));
        Assert.Equal(speed, LibC.cfgetispeed(&t));
    }

    [Fact]
    public void SpeedConstants_AllUseTheSameEncoding()
    {
        // Either every B* constant is its baud rate (glibc >= 2.42) or none is.
        var isBaudRate = LibC.B9600 == 9600;
        foreach (var property in typeof(LibC).GetProperties().Where(p => p.Name.Length > 1 && p.Name[0] == 'B' && p.Name[1..].All(char.IsAsciiDigit) && p.Name != "B0"))
        {
            var baud = uint.Parse(property.Name[1..], System.Globalization.CultureInfo.InvariantCulture);
            Assert.Equal(isBaudRate, (uint)property.GetValue(null)! == baud);
        }
    }
}
