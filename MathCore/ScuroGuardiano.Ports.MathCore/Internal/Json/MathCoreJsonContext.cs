// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Text.Json.Serialization;

namespace ScuroGuardiano.Ports.MathCore.Internal.Json;

/// <summary>
/// Source-generated (reflection-free, trimming/AOT-safe) serialization of the JSON contract with
/// the Rust shim (<c>rust/shim/src/lib.rs</c>). Strict on purpose: both sides ship together, so a
/// missing, unknown or <see langword="null"/> member means the contract drifted.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    RespectNullableAnnotations = true,
    RespectRequiredConstructorParameters = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(ConfigDto))]
[JsonSerializable(typeof(SnippetDto[]))]
[JsonSerializable(typeof(LatexError))]
[JsonSerializable(typeof(MacroErrorDto))]
[JsonSerializable(typeof(SnippetResultDto[]))]
internal sealed partial class MathCoreJsonContext : JsonSerializerContext;
