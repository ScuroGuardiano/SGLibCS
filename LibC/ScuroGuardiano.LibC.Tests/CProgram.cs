// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// Model: Gemini 4 Neon
// ====================================

using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace ScuroGuardiano.LibC.Tests;

/// <summary>A C program that is compiled with gcc to compare the bindings with the C headers.</summary>
internal sealed class CProgram : IDisposable
{
    // Newer gcc versions warn about the dummy arguments the function tests pass ((T*)1).
    private static readonly string[] Warnings = ["-Werror", "-Wno-stringop-overflow", "-Wno-stringop-overread", "-Wno-deprecated-declarations"];

    private readonly StringBuilder _program = new();
    private readonly string _directory = Directory.CreateTempSubdirectory("libc-tests-").FullName;
    private bool _hasMain;

    public void Define(string symbol) => _program.AppendLine(CultureInfo.InvariantCulture, $"#define {symbol}");

    public void Include(string header) => _program.AppendLine(CultureInfo.InvariantCulture, $"#include <{header}>");

    public void Include(CIncludes includes)
    {
        if (includes.GnuSource)
        {
            Define("_GNU_SOURCE");
        }

        foreach (var header in includes.Headers)
        {
            Include(header);
        }
    }

    public void StaticAssert(string condition, string message) => _program.AppendLine(CultureInfo.InvariantCulture, $"_Static_assert({condition}, \"{message}\");");

    public void AppendLine(string line) => _program.AppendLine(line);

    public void BeginMain()
    {
        if (_hasMain)
        {
            throw new InvalidOperationException("Program already has a main function");
        }

        _hasMain = true;
        _program.AppendLine("int main(int argc, char* argv[]) {");
    }

    public void EndMain()
    {
        _program.AppendLine("return 0;");
        _program.AppendLine("}");
    }

    public void AddCall(string? returnVariable, string functionName, IEnumerable<string> arguments)
    {
        var call = $"{functionName}({string.Join(", ", arguments)});";
        _program.AppendLine(returnVariable is null ? call : $"{returnVariable} = {call}");
    }

    /// <summary>Compiles the program and returns the path of the executable. Fails the test with gcc's output on error.</summary>
    public string Compile()
    {
        if (!_hasMain)
        {
            BeginMain();
            EndMain();
        }

        var source = Path.Combine(_directory, "program.c");
        var output = Path.Combine(_directory, "program");
        File.WriteAllText(source, _program.ToString());

        var startInfo = new ProcessStartInfo("gcc")
        {
            RedirectStandardError = true,
        };
        startInfo.ArgumentList.Add(source);
        foreach (var warning in Warnings)
        {
            startInfo.ArgumentList.Add(warning);
        }

        // 32-bit glibc platforms are bound with _FILE_OFFSET_BITS=64 (the *64 entry points).
        if (IntPtr.Size == 4)
        {
            startInfo.ArgumentList.Add("-D_FILE_OFFSET_BITS=64");
        }

        startInfo.ArgumentList.Add("-o");
        startInfo.ArgumentList.Add(output);
        startInfo.ArgumentList.Add("-lpthread");
        startInfo.ArgumentList.Add("-ldl");

        using var gcc = Process.Start(startInfo) ?? throw new InvalidOperationException("Could not start gcc");
        var errors = gcc.StandardError.ReadToEnd();
        gcc.WaitForExit();
        Assert.True(gcc.ExitCode == 0, errors);
        return output;
    }

    public override string ToString() => _program.ToString();

    public void Dispose() => Directory.Delete(_directory, recursive: true);
}
