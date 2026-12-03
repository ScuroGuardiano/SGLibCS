namespace ScuroGuardiano.Ports.MathCore;

/// <summary>Base class of all exceptions thrown by ScuroGuardiano.Ports.MathCore.</summary>
public class MathCoreException : Exception
{
    /// <summary>Creates the exception.</summary>
    public MathCoreException()
    {
    }

    /// <summary>Creates the exception.</summary>
    public MathCoreException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    public MathCoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The LaTeX input is invalid. The converter stays usable.</summary>
public sealed class LatexConversionException : MathCoreException
{
    /// <summary>Creates the exception.</summary>
    public LatexConversionException(LatexError error, string latex)
        : base($"Invalid LaTeX at position {error?.Start}: {error?.Message}")
    {
        ArgumentNullException.ThrowIfNull(error);
        Error = error;
        Latex = latex;
    }

    /// <summary>Details of the error.</summary>
    public LatexError Error { get; }

    /// <summary>The input that failed.</summary>
    public string Latex { get; }
}

/// <summary>A macro from <see cref="MathCoreOptions.Macros"/> could not be parsed.</summary>
public sealed class MacroDefinitionException : MathCoreException
{
    /// <summary>Creates the exception.</summary>
    public MacroDefinitionException(int macroIndex, string macroName, string definition, LatexError error)
        : base($"Invalid macro #{macroIndex} '\\{macroName}': {error?.Message}")
    {
        ArgumentNullException.ThrowIfNull(error);
        MacroIndex = macroIndex;
        MacroName = macroName;
        Definition = definition;
        Error = error;
    }

    /// <summary>Index of the macro in <see cref="MathCoreOptions.Macros"/>.</summary>
    public int MacroIndex { get; }

    /// <summary>Name of the offending macro.</summary>
    public string MacroName { get; }

    /// <summary>Its definition. <see cref="LatexError.Start"/>/<see cref="LatexError.End"/> index into this string.</summary>
    public string Definition { get; }

    /// <summary>Details of the error.</summary>
    public LatexError Error { get; }
}

/// <summary>Why the sandbox aborted a call.</summary>
public enum SandboxFailure
{
    /// <summary><see cref="SandboxLimits.Timeout"/> elapsed.</summary>
    Timeout,

    /// <summary><see cref="SandboxLimits.MaxMemoryBytes"/> was reached.</summary>
    OutOfMemory,

    /// <summary>The wasm stack overflowed (e.g. absurdly deep nesting).</summary>
    StackOverflow,

    /// <summary>math-core panicked (a bug in math-core or the shim).</summary>
    Panic,

    /// <summary>Any other WebAssembly trap or runtime error.</summary>
    Trap,
}

/// <summary>
/// The WebAssembly sandbox aborted the call. The input was not necessarily invalid LaTeX; it hit a
/// resource limit or a bug. The converter discards the sandbox and transparently creates a fresh
/// one on its next call, which also resets its global state (equation numbers, labels,
/// <c>\newcommand</c>s).
/// </summary>
public sealed class MathCoreSandboxException : MathCoreException
{
    /// <summary>Creates the exception.</summary>
    public MathCoreSandboxException(SandboxFailure reason, string message, string? diagnostics = null, Exception? innerException = null)
        : base(message, innerException!)
    {
        Reason = reason;
        Diagnostics = diagnostics;
    }

    /// <summary>What went wrong.</summary>
    public SandboxFailure Reason { get; }

    /// <summary>What the module wrote to stderr before aborting (e.g. the Rust panic message), if anything.</summary>
    public string? Diagnostics { get; }
}
