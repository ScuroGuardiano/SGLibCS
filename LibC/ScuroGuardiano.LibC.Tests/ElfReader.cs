// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Diagnostics;

namespace ScuroGuardiano.LibC.Tests;

internal static class ElfReader
{
    /// <summary>Names (without version) of the symbols an ELF file imports, read with readelf.</summary>
    public static HashSet<string> GetUndefinedSymbols(string elfFile)
    {
        var startInfo = new ProcessStartInfo("readelf") { RedirectStandardOutput = true };
        startInfo.ArgumentList.Add("-W");
        startInfo.ArgumentList.Add("-s");
        startInfo.ArgumentList.Add(elfFile);
        using var readelf = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start readelf");

        var undefinedSymbols = new HashSet<string>();
        while (readelf.StandardOutput.ReadLine() is { } line)
        {
            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts is [_, _, _, _, _, _, "UND", var name, ..])
            {
                undefinedSymbols.Add(name.Split('@', 2)[0]);
            }
        }

        readelf.WaitForExit();
        Assert.Equal(0, readelf.ExitCode);
        return undefinedSymbols;
    }
}
