// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

namespace ScuroGuardiano.Ports.MathCore.Tests;

/// <summary>Tests that observe process-wide state (GC, shared counters) and must run alone.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class NonParallelDefinition
{
    public const string Name = "NonParallel";
}
