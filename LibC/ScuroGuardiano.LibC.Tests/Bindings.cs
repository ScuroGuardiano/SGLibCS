// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Reflection;

namespace ScuroGuardiano.LibC.Tests;

/// <summary>Reflection over the bindings under test.</summary>
internal static class Bindings
{
    public static Assembly Assembly => typeof(LibC).Assembly;

    /// <summary>The native symbol a P/Invoke calls, or null if the method is not a P/Invoke.</summary>
    /// <remarks>
    /// Read by name: the netstandard2.0 build declares its own (internal) LibraryImportAttribute.
    /// </remarks>
    public static (string Library, string Symbol)? GetImport(MethodInfo method)
    {
        var import = method.GetCustomAttributesData()
            .FirstOrDefault(a => a.AttributeType.FullName == "System.Runtime.InteropServices.LibraryImportAttribute");
        if (import is null)
        {
            return null;
        }

        var entryPoint = import.NamedArguments.FirstOrDefault(a => a.MemberName == "EntryPoint").TypedValue.Value as string;
        return ((string)import.ConstructorArguments[0].Value!, entryPoint ?? method.Name);
    }

    /// <summary>Public static properties of <see cref="LibC"/>: the constants.</summary>
    public static IEnumerable<PropertyInfo> Constants =>
        typeof(LibC).GetProperties(BindingFlags.Public | BindingFlags.Static);

    /// <summary>The value of a constant as a C expression.</summary>
    public static unsafe string GetConstantValue(PropertyInfo property) => property.GetValue(null) switch
    {
        Pointer pointer => $"(void*){(nint)Pointer.Unbox(pointer)}",
        // Negative values as hex: the C constant may be unsigned (e.g. _IOR(...) ioctl numbers).
        int i when i < 0 => $"0x{i:x}",
        long l when l < 0 => $"0x{l:x}",
        uint u => $"{u}U",
        ulong u => $"{u}UL",
        var value => Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture)!,
    };
}
