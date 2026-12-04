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
