// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace System.Runtime.InteropServices;

/// <summary>
/// netstandard2.0 only: stands in for the .NET 7+ attribute, so the bindings are declared once. The
/// methods are implemented as DllImports by tools/DllImportGenerator.
/// </summary>
[AttributeUsage(AttributeTargets.Method, Inherited = false)]
internal sealed class LibraryImportAttribute(string libraryName) : Attribute
{
    public string LibraryName { get; } = libraryName;
    public string? EntryPoint { get; set; }
    public bool SetLastError { get; set; }
}
