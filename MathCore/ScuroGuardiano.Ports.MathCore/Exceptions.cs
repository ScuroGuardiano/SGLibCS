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

/// <summary>Why the conversion engine (not the LaTeX) failed.</summary>
public enum EngineFailure
{
    /// <summary>The Wasm engine's timeout elapsed.</summary>
    Timeout,

    /// <summary>The Wasm engine's memory limit was reached.</summary>
    OutOfMemory,

    /// <summary>The Wasm engine's stack overflowed (e.g. absurdly deep nesting).</summary>
    StackOverflow,

    /// <summary>math-core panicked, i.e. hit a bug in math-core or in the wrapper.</summary>
    Panic,

    /// <summary>Any other WebAssembly trap or runtime error (Wasm engine).</summary>
    Trap,

    /// <summary>The engine cannot run here, e.g. there is no native library for this OS/architecture.</summary>
    Unavailable,
}

/// <summary>
/// The conversion engine failed. The input was not necessarily invalid LaTeX: it hit a resource
/// limit of the Wasm sandbox, a bug (panic), or the engine is not available on this platform.
/// </summary>
/// <remarks>
/// <para>
/// Wasm: the sandbox is discarded and transparently recreated on the next call, which also resets
/// the global state (equation numbers, labels, <c>\newcommand</c>s).
/// </para>
/// <para>
/// Native: a panic is caught at the library boundary and the converter stays usable. If the panic
/// interrupted a global-state operation, the global state is reset.
/// </para>
/// </remarks>
public sealed class MathCoreEngineException : MathCoreException
{
    /// <summary>Creates the exception.</summary>
    public MathCoreEngineException(EngineFailure reason, string message, string? diagnostics = null, Exception? innerException = null)
        : base(message, innerException!)
    {
        Reason = reason;
        Diagnostics = diagnostics;
    }

    /// <summary>What went wrong.</summary>
    public EngineFailure Reason { get; }

    /// <summary>Extra details, e.g. the Rust panic message and location, if any.</summary>
    public string? Diagnostics { get; }
}
