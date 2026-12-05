namespace ScuroGuardiano.Ports.MathCore;

/// <summary>Base class of all exceptions thrown by ScuroGuardiano.Ports.MathCore.</summary>
public class MathCoreException : Exception
{
    /// <summary>Creates the exception.</summary>
    internal MathCoreException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    internal MathCoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
