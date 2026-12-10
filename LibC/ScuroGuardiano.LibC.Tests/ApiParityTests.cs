// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Gemini 4 Neon
// ====================================

using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

namespace ScuroGuardiano.LibC.Tests;

public class ApiParityTests
{
    private static readonly string[] Rids = ["linux-x64", "linux-arm64", "linux-arm"];

    [Fact]
    public void PublicApiSurface_IsIdenticalAcrossAllRids()
    {
        var metadata = typeof(ApiParityTests).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .ToDictionary(a => a.Key, a => a.Value ?? "");

        var rootDir = metadata["LibCRootDir"];
        var configuration = metadata["LibCConfiguration"];
        var tfm = metadata["LibCTargetFramework"];

        var surfaces = new Dictionary<string, HashSet<string>>();
        foreach (var rid in Rids)
        {
            var dllPath = Path.Combine(rootDir, $"ScuroGuardiano.LibC.{rid}", "bin", configuration, tfm, "ScuroGuardiano.LibC.dll");
            Assert.True(File.Exists(dllPath), $"Expected RID assembly at {dllPath}");

            var alc = new AssemblyLoadContext($"parity-{rid}", isCollectible: true);
            try
            {
                var asm = alc.LoadFromAssemblyPath(dllPath);
                surfaces[rid] = CollectPublicSurface(asm);
            }
            finally
            {
                alc.Unload();
            }
        }

        var baseline = surfaces["linux-x64"];
        foreach (var rid in Rids.Skip(1))
        {
            var other = surfaces[rid];
            var onlyInX64 = baseline.Except(other).OrderBy(s => s, StringComparer.Ordinal).ToArray();
            var onlyInOther = other.Except(baseline).OrderBy(s => s, StringComparer.Ordinal).ToArray();

            Assert.True(
                onlyInX64.Length == 0 && onlyInOther.Length == 0,
                $"Public API mismatch between linux-x64 and {rid} ({tfm}):\n" +
                $"Only in linux-x64 ({onlyInX64.Length}):\n  {string.Join("\n  ", onlyInX64)}\n" +
                $"Only in {rid} ({onlyInOther.Length}):\n  {string.Join("\n  ", onlyInOther)}");
        }
    }

    private static HashSet<string> CollectPublicSurface(Assembly assembly)
    {
        const BindingFlags Flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        var entries = new HashSet<string>(StringComparer.Ordinal);

        foreach (var type in assembly.GetExportedTypes())
        {
            if (type.IsDefined(typeof(CompilerGeneratedAttribute), inherit: false))
            {
                continue;
            }

            var kind = type.IsEnum ? "enum" : type.IsValueType ? "struct" : type.IsInterface ? "interface" : "class";
            var ifaces = string.Join(",", type.GetInterfaces().Select(FormatType).OrderBy(s => s, StringComparer.Ordinal));
            entries.Add($"T:{kind}:{type.FullName}:base={FormatType(type.BaseType)}:ifaces=[{ifaces}]");

            foreach (var ctor in type.GetConstructors(Flags))
            {
                entries.Add($"C:{type.FullName}({FormatParams(ctor.GetParameters())})");
            }

            foreach (var method in type.GetMethods(Flags))
            {
                var staticMod = method.IsStatic ? "static " : "";
                var genArgs = method.IsGenericMethodDefinition ? $"<{string.Join(",", method.GetGenericArguments().Select(a => a.Name))}>" : "";
                entries.Add($"M:{staticMod}{FormatType(method.ReturnType)} {type.FullName}.{method.Name}{genArgs}({FormatParams(method.GetParameters())})");
            }

            foreach (var prop in type.GetProperties(Flags))
            {
                var accessors = (prop.GetGetMethod(false) is not null ? "get;" : "") + (prop.GetSetMethod(false) is not null ? "set;" : "");
                entries.Add($"P:{FormatType(prop.PropertyType)} {type.FullName}.{prop.Name}{{{accessors}}}");
            }

            foreach (var field in type.GetFields(Flags))
            {
                var mods = (field.IsStatic ? "static " : "") + (field.IsLiteral ? "const " : field.IsInitOnly ? "readonly " : "");
                var fieldType = field.GetCustomAttribute<FixedBufferAttribute>() is { } fixedBuf
                    ? $"fixed {FormatType(fixedBuf.ElementType)}[{fixedBuf.Length}]"
                    : FormatType(field.FieldType);
                entries.Add($"F:{mods}{fieldType} {type.FullName}.{field.Name}");
            }

            foreach (var ev in type.GetEvents(Flags))
            {
                entries.Add($"E:{FormatType(ev.EventHandlerType)} {type.FullName}.{ev.Name}");
            }
        }

        return entries;
    }

    private static string FormatParams(ParameterInfo[] parameters) =>
        string.Join(", ", parameters.Select(p => $"{(p.IsOut ? "out " : p.IsIn ? "in " : "")}{FormatType(p.ParameterType)} {p.Name}"));

    private static string FormatType(Type? type)
    {
        if (type is null)
        {
            return "";
        }

        if (type.IsPointer)
        {
            return FormatType(type.GetElementType()) + "*";
        }

        if (type.IsByRef)
        {
            return "ref " + FormatType(type.GetElementType());
        }

        if (type.IsArray)
        {
            return FormatType(type.GetElementType()) + "[]";
        }

        if (type.IsGenericType)
        {
            var def = type.GetGenericTypeDefinition().FullName ?? type.Name;
            var args = string.Join(",", type.GetGenericArguments().Select(FormatType));
            return $"{def}<{args}>";
        }

        return type.FullName ?? type.Name;
    }
}
