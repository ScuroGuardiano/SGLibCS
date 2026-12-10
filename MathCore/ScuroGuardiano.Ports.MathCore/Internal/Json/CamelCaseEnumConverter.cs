// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

using System.Text.Json;
using System.Text.Json.Serialization;

namespace ScuroGuardiano.Ports.MathCore.Internal.Json;

/// <summary>Writes enum values as camelCase names (<c>PrettyPrint.Auto</c> → <c>"auto"</c>), as the shim expects.</summary>
internal sealed class CamelCaseEnumConverter<TEnum>()
    : JsonStringEnumConverter<TEnum>(JsonNamingPolicy.CamelCase, allowIntegerValues: false)
    where TEnum : struct, Enum;
