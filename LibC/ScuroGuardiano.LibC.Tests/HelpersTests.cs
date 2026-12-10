// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

namespace ScuroGuardiano.LibC.Tests;

public unsafe class HelpersTests
{
    [Fact]
    public void CMSG_LEN_And_CMSG_SPACE_MatchCMacros()
    {
        using var program = new CProgram();
        program.Include("sys/socket.h");
        foreach (var len in new[] { 0, 1, 4, 7, 8, 12, 16, 20 })
        {
            program.StaticAssert($"CMSG_LEN({len}) == {LibC.CMSG_LEN(len)}", $"CMSG_LEN({len}) mismatch");
            program.StaticAssert($"CMSG_SPACE({len}) == {LibC.CMSG_SPACE(len)}", $"CMSG_SPACE({len}) mismatch");
            program.StaticAssert($"CMSG_ALIGN({len}) == {LibC.CMSG_ALIGN(len)}", $"CMSG_ALIGN({len}) mismatch");
        }

        program.Compile();
    }

    [Fact]
    public void CMSG_LEN_DoesNotPadPayload()
    {
        // 4-byte SCM_RIGHTS (1 fd) and 12-byte SCM_CREDENTIALS (struct ucred)
        Assert.Equal(LibC.CMSG_ALIGN(SizeOf.cmsghdr) + 4, LibC.CMSG_LEN(4));
        Assert.Equal(LibC.CMSG_ALIGN(SizeOf.cmsghdr) + 12, LibC.CMSG_LEN(12));

        if (SizeOf.size_t == 8)
        {
            Assert.Equal(20, LibC.CMSG_LEN(4));
            Assert.Equal(24, LibC.CMSG_SPACE(4));
            Assert.Equal(28, LibC.CMSG_LEN(12));
            Assert.Equal(32, LibC.CMSG_SPACE(12));
        }
    }

    [Fact]
    public void CMSG_NXTHDR_WalksMultipleMessages()
    {
        var totalSize = LibC.CMSG_SPACE(4) + LibC.CMSG_SPACE(12);
        var buf = stackalloc byte[totalSize];
        new Span<byte>(buf, totalSize).Clear();

        msghdr msg = default;
        msg.msg_control = buf;
        msg.msg_controllen = totalSize;

        var first = LibC.CMSG_FIRSTHDR(&msg);
        Assert.True(first is not null);
        Assert.Equal((nint)buf, (nint)first);
        first->cmsg_len = LibC.CMSG_LEN(4);
        first->cmsg_level = LibC.SOL_SOCKET;
        first->cmsg_type = LibC.SCM_RIGHTS;

        var second = LibC.CMSG_NXTHDR(&msg, first);
        Assert.True(second is not null);
        Assert.Equal((nint)(buf + LibC.CMSG_SPACE(4)), (nint)second);
        second->cmsg_len = LibC.CMSG_LEN(12);
        second->cmsg_level = LibC.SOL_SOCKET;
        second->cmsg_type = LibC.SCM_CREDENTIALS;

        var third = LibC.CMSG_NXTHDR(&msg, second);
        Assert.True(third is null);
    }

    [Fact]
    public void CMSG_NXTHDR_AcceptsExactFitTrailingHeaderAndRejectsShortBuffer()
    {
        var exactSize = LibC.CMSG_SPACE(4) + SizeOf.cmsghdr;
        var buf = stackalloc byte[exactSize];
        new Span<byte>(buf, exactSize).Clear();

        msghdr msg = default;
        msg.msg_control = buf;
        msg.msg_controllen = exactSize;

        var first = LibC.CMSG_FIRSTHDR(&msg);
        Assert.True(first is not null);
        first->cmsg_len = LibC.CMSG_LEN(4);

        var second = LibC.CMSG_NXTHDR(&msg, first);
        Assert.True(second is not null);
        Assert.Equal((nint)(buf + LibC.CMSG_SPACE(4)), (nint)second);
        second->cmsg_len = SizeOf.cmsghdr;
        Assert.True(LibC.CMSG_NXTHDR(&msg, second) is null);

        // One byte short of fitting the trailing header must return null.
        msg.msg_controllen = exactSize - 1;
        Assert.True(LibC.CMSG_NXTHDR(&msg, first) is null);
    }

    [Theory]
    [InlineData(0u)]
    [InlineData(1u)]
    [InlineData(0x7FFFFFF9u)]
    [InlineData(0x7FFFFFFFu)]
    [InlineData(0x80000000u)]
    [InlineData(0xFFFFFFF0u)]
    [InlineData(0xFFFFFFFFu)]
    public void CMSG_NXTHDR_RejectsMalformedAndOverflowingLengths(uint malformedLen)
    {
        var totalSize = LibC.CMSG_SPACE(4) + LibC.CMSG_SPACE(4);
        var buf = stackalloc byte[totalSize];
        new Span<byte>(buf, totalSize).Clear();

        msghdr msg = default;
        msg.msg_control = buf;
        msg.msg_controllen = totalSize;

        var first = LibC.CMSG_FIRSTHDR(&msg);
        Assert.True(first is not null);
        first->cmsg_len = malformedLen;

        Assert.True(LibC.CMSG_NXTHDR(&msg, first) is null);
    }

    [Fact]
    public void CMSG_FIRSTHDR_ReturnsNullWhenControlBufferTooSmall()
    {
        var buf = stackalloc byte[SizeOf.cmsghdr];
        msghdr msg = default;
        msg.msg_control = buf;
        msg.msg_controllen = SizeOf.cmsghdr - 1;

        Assert.True(LibC.CMSG_FIRSTHDR(&msg) is null);

        msg.msg_controllen = SizeOf.cmsghdr;
        Assert.Equal((nint)buf, (nint)LibC.CMSG_FIRSTHDR(&msg));
    }

    [Fact]
    public void CPU_SET_S_IgnoresNegativeCpuWithoutCorruptingMemory()
    {
        const int CanaryBytes = 64;
        var totalBytes = CanaryBytes + SizeOf.cpu_set_t + CanaryBytes;
        var raw = stackalloc byte[totalBytes];
        new Span<byte>(raw, totalBytes).Fill(0xA5);

        var set = (cpu_set_t*)(raw + CanaryBytes);
        LibC.CPU_ZERO(set);

        foreach (var badCpu in new[] { -1, -2, -8, -64, -1024, int.MinValue })
        {
            LibC.CPU_SET_S(badCpu, SizeOf.cpu_set_t, set);
            Assert.False(LibC.CPU_ISSET_S(badCpu, SizeOf.cpu_set_t, set));
            LibC.CPU_CLR_S(badCpu, SizeOf.cpu_set_t, set);
        }

        for (var i = 0; i < CanaryBytes; i++)
        {
            Assert.Equal(0xA5, raw[i]);
            Assert.Equal(0xA5, raw[CanaryBytes + SizeOf.cpu_set_t + i]);
        }

        Assert.Equal(0, LibC.CPU_COUNT(set));
    }

    [Fact]
    public void CPU_SET_S_DoesNotOverflowNonWordMultipleSize()
    {
        // Buffer size is 1.5 * sizeof(size_t) (e.g. 12 bytes on 64-bit, 6 bytes on 32-bit).
        var partialSize = SizeOf.size_t + SizeOf.size_t / 2;
        var totalBytes = SizeOf.size_t * 4;
        var raw = stackalloc byte[totalBytes];
        new Span<byte>(raw, totalBytes).Fill(0x5A);

        var set = (cpu_set_t*)raw;
        LibC.CPU_ZERO_S(partialSize, set);

        var bitsPerWord = 8 * SizeOf.size_t;

        // Valid bits within the first full word.
        LibC.CPU_SET_S(0, partialSize, set);
        LibC.CPU_SET_S(bitsPerWord - 1, partialSize, set);
        Assert.True(LibC.CPU_ISSET_S(0, partialSize, set));
        Assert.True(LibC.CPU_ISSET_S(bitsPerWord - 1, partialSize, set));

        // Bit in the trailing partial word must be ignored so no out-of-bounds size_t write occurs.
        LibC.CPU_SET_S(bitsPerWord, partialSize, set);
        Assert.False(LibC.CPU_ISSET_S(bitsPerWord, partialSize, set));
        LibC.CPU_CLR_S(bitsPerWord, partialSize, set);

        // Canary bytes starting at offset SizeOf.size_t must remain untouched.
        for (var i = SizeOf.size_t; i < totalBytes; i++)
        {
            Assert.Equal(0x5A, raw[i]);
        }

        LibC.CPU_CLR_S(0, partialSize, set);
        LibC.CPU_CLR_S(bitsPerWord - 1, partialSize, set);
        Assert.False(LibC.CPU_ISSET_S(0, partialSize, set));
        Assert.False(LibC.CPU_ISSET_S(bitsPerWord - 1, partialSize, set));
    }

    [Fact]
    public void CPU_SET_ValidBoundaryBitsAndOutOfRange()
    {
        cpu_set_t set;
        LibC.CPU_ZERO(&set);

        foreach (var cpu in new[] { 0, 1, 31, 32, 63, 64, LibC.CPU_SETSIZE - 1 })
        {
            LibC.CPU_SET(cpu, &set);
            Assert.True(LibC.CPU_ISSET(cpu, &set));
        }

        Assert.Equal(7, LibC.CPU_COUNT(&set));

        LibC.CPU_SET(LibC.CPU_SETSIZE, &set);
        Assert.False(LibC.CPU_ISSET(LibC.CPU_SETSIZE, &set));
        Assert.Equal(7, LibC.CPU_COUNT(&set));

        LibC.CPU_CLR(LibC.CPU_SETSIZE - 1, &set);
        Assert.False(LibC.CPU_ISSET(LibC.CPU_SETSIZE - 1, &set));
        Assert.Equal(6, LibC.CPU_COUNT(&set));
    }

    [Fact]
    public void PollAndPpollAndRaise_SetErrnoOnFailure()
    {
        // Prime errno with EBADF via close(-1), then verify poll sets EINVAL.
        Assert.Equal(-1, LibC.close(-1));
        Assert.Equal(LibC.EBADF, LibC.errno);

        rlimit nofile = default;
        Assert.Equal(0, LibC.getrlimit(LibC.RLIMIT_NOFILE, &nofile));
        ulong_t tooManyFds = nofile.rlim_cur < ulong.MaxValue ? (ulong_t)(nofile.rlim_cur + 1) : (ulong_t)int.MaxValue;
        Assert.Equal(-1, LibC.poll(null, tooManyFds, 0));
        Assert.Equal(LibC.EINVAL, LibC.errno);

        // Prime errno with EBADF again, then verify ppoll sets EINVAL on negative tv_nsec.
        Assert.Equal(-1, LibC.close(-1));
        Assert.Equal(LibC.EBADF, LibC.errno);

        timespec badTimeout = new() { tv_sec = 0, tv_nsec = -1 };
        Assert.Equal(-1, LibC.ppoll(null, 0, &badTimeout, null));
        Assert.Equal(LibC.EINVAL, LibC.errno);

        // Prime errno with EBADF again, then verify raise(-1) sets EINVAL.
        Assert.Equal(-1, LibC.close(-1));
        Assert.Equal(LibC.EBADF, LibC.errno);

        Assert.NotEqual(0, LibC.raise(-1));
        Assert.Equal(LibC.EINVAL, LibC.errno);
    }

    [Fact]
    public void GROUP_FILTER_SIZE_ValidatesArguments()
    {
        Assert.Equal(SizeOf.group_filter - SizeOf.sockaddr_storage, LibC.GROUP_FILTER_SIZE(0));
        Assert.Equal(SizeOf.group_filter, LibC.GROUP_FILTER_SIZE(1));
        Assert.Equal(SizeOf.group_filter + 2 * SizeOf.sockaddr_storage, LibC.GROUP_FILTER_SIZE(3));

        Assert.Throws<ArgumentOutOfRangeException>(() => LibC.GROUP_FILTER_SIZE(-1));
        Assert.Throws<OverflowException>(() => LibC.GROUP_FILTER_SIZE(int.MaxValue));
    }
}
