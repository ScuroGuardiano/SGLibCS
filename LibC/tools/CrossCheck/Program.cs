// ====================================
// ====== AI TRANSPARENCY NOTICE ======
// This file was created by an AI
//
// Model: Claude Opus 5.5
// ====================================

// CrossCheck layouts   <assembly> <pointer size> <StructTests.cs> <out dir>
// CrossCheck constants <assembly> <ConstantsTests.cs> <out dir>
// CrossCheck imports   <assembly>
//
// The assembly is only inspected: its constants are property getters (plain IL), so they can be read
// here, but struct layouts are computed with the target's pointer size instead of Marshal.SizeOf.
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;

var assembly = System.Runtime.Loader.AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[1]));
var libc = assembly.GetType("ScuroGuardiano.LibC.LibC", throwOnError: true)!;

switch (args[0])
{
    case "layouts":
        Layouts.Write(assembly, int.Parse(args[2], CultureInfo.InvariantCulture), File.ReadAllText(args[3]), args[4]);
        break;
    case "constants":
        Constants.Write(libc, File.ReadAllText(args[2]), args[3]);
        break;
    case "imports":
        foreach (var method in assembly.GetTypes().SelectMany(t => t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)))
        {
            // LibraryImport generates a DllImport stub.
            if (method.GetCustomAttribute<DllImportAttribute>() is { } import)
            {
                Console.WriteLine($"{import.Value} {import.EntryPoint ?? method.Name}");
            }
        }

        break;
    default:
        Console.Error.WriteLine("usage: CrossCheck layouts|constants|imports ...");
        return 1;
}

return 0;

internal static class Source
{
    /// <summary>The strings of a <c>Name = [ "a", "b" ]</c> array in a test source file.</summary>
    public static string[] StringArray(string source, string name)
    {
        var match = Regex.Match(source, $@"\b{name}\s*=\s*\[(.*?)\];", RegexOptions.Singleline);
        return match.Success ? Strings(match.Groups[1].Value) : throw new InvalidOperationException($"{name} not found");
    }

    public static string[] Strings(string text) => Regex.Matches(text, "\"([^\"]+)\"").Select(m => m.Groups[1].Value).ToArray();
}

internal static class Constants
{
    public static void Write(Type libc, string testSource, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var headers = Source.StringArray(testSource, "Headers");
        var kernelHeaders = Source.StringArray(testSource, "KernelOnlyHeaders");
        var kernelPrefixes = Source.StringArray(testSource, "KernelOnlyPrefixes");
        var skipped = Source.StringArray(testSource, "Skipped");
        var constants = libc.GetProperties(BindingFlags.Public | BindingFlags.Static)
            .Where(p => p.PropertyType.IsPrimitive && !skipped.Contains(p.Name))
            .Select(p => (p.Name, Value: p.GetValue(null)!))
            .ToArray();
        bool IsKernelOnly(string name) => kernelPrefixes.Any(p => name.StartsWith(p, StringComparison.Ordinal));
        static bool IsSyscall(string name) => name.StartsWith("SYS_", StringComparison.Ordinal);

        var c = new StringBuilder("#define _GNU_SOURCE\n");
        foreach (var h in headers) c.Append(CultureInfo.InvariantCulture, $"#include <{h}>\n");
        foreach (var (name, value) in constants.Where(x => !IsKernelOnly(x.Name) && !IsSyscall(x.Name)))
        {
            var check = SpeedBaudRate(name) is { } baud ? SpeedAssert(libc, name, baud) : Assert(name, value);
            c.Append(CultureInfo.InvariantCulture, $"#ifdef {name}\n{check}#endif\n");
        }

        File.WriteAllText(Path.Combine(outDir, "constants.c"), c.ToString());

        c = new StringBuilder("#include <linux/types.h>\n#include <linux/time_types.h>\n");
        foreach (var h in kernelHeaders) c.Append(CultureInfo.InvariantCulture, $"#include <{h}>\n");
        foreach (var (name, value) in constants.Where(x => IsKernelOnly(x.Name))) c.Append(Assert(name, value));
        File.WriteAllText(Path.Combine(outDir, "kernel-constants.c"), c.ToString());

        var optional = Source.StringArray(testSource, "SyscallsNotOnEveryArchitecture");
        c = new StringBuilder("#include <asm/unistd.h>\n");
        foreach (var (name, value) in constants.Where(x => IsSyscall(x.Name)))
        {
            var nr = "__NR_" + name["SYS_".Length..];
            var check = Assert(nr, value, name);
            c.Append(optional.Contains(name) ? $"#ifdef {nr}\n{check}#endif\n" : check);
        }

        File.WriteAllText(Path.Combine(outDir, "syscalls.c"), c.ToString());
    }

    // The baud rate a speed_t constant stands for, or null for any other constant.
    private static uint? SpeedBaudRate(string name) => name switch
    {
        "EXTA" => 19200,
        "EXTB" => 38400,
        "B0" => null,
        _ when Regex.IsMatch(name, @"^B\d+$") => uint.Parse(name[1..], CultureInfo.InvariantCulture),
        _ => null,
    };

    // The B* speed constants follow the glibc the process runs on (see termios.cs): the baud rate
    // itself since glibc 2.42, the CBAUD code before. Check the one the target headers have.
    private static string SpeedAssert(Type libc, string name, uint baud)
    {
        var toCbaud = libc.GetNestedType("TermiosSpeed", BindingFlags.NonPublic)!
            .GetMethod("ToCbaud", BindingFlags.Public | BindingFlags.Static)!;
        var cbaud = (uint)toCbaud.Invoke(null, [baud])!;
        return $"#if __GLIBC__ > 2 || (__GLIBC__ == 2 && __GLIBC_MINOR__ >= 42)\n{Assert(name, baud)}#else\n{Assert(name, cbaud)}#endif\n";
    }

    private static string Assert(string expression, object value, string? name = null) =>
        $"_Static_assert({expression} == {CValue(value)}, \"{name ?? expression} = {value}\");\n";

    // Same forms as the tests (Bindings.GetConstantValue).
    private static string CValue(object value) => value switch
    {
        int i when i < 0 => $"0x{i:x}",
        long l when l < 0 => $"0x{l:x}",
        uint u => $"{u}U",
        ulong u => $"{u}UL",
        _ => Convert.ToString(value, CultureInfo.InvariantCulture)!,
    };
}

internal static class Layouts
{
    private static readonly HashSet<string> SkipSizeCheck = ["msghdr.msg_controllen", "msghdr.msg_iovlen", "cmsghdr.cmsg_len"];
    private static readonly HashSet<string> RenamedFields = ["ip_opts.ip_opts_", "scm_timestamping.ts0", "scm_timestamping.ts1", "scm_timestamping.ts2"];
    private static readonly HashSet<string> Typedefs =
    [
        "epoll_data_t", "cpu_set_t", "stack_t", "siginfo_t", "sigset_t", "sigevent_t", "Dl_info",
    ];

    public static void Write(Assembly assembly, int pointerSize, string structTests, string outDir)
    {
        Directory.CreateDirectory(outDir);
        var calculator = new Calculator(pointerSize);
        var sizeOf = assembly.GetType("ScuroGuardiano.LibC.SizeOf", throwOnError: true)!;
        foreach (Match row in Regex.Matches(structTests, @"\{\s*(?<inc>new CIncludes\([^)]*\)|""[^""]+"")\s*,\s*typeof\((?<type>\w+)\)\s*\}"))
        {
            var name = row.Groups["type"].Value;
            var type = assembly.GetTypes().Single(t => t.Name == name && t.IsValueType);
            var cName = Typedefs.Contains(name) || name.EndsWith("_t", StringComparison.Ordinal) || name == "syscall_arg" ? name : name == "sigval" ? "union sigval" : $"struct {name}";
            var (size, _) = calculator.Layout(type);

            var c = new StringBuilder("#define _GNU_SOURCE\n");
            foreach (var h in Source.Strings(row.Groups["inc"].Value)) c.Append(CultureInfo.InvariantCulture, $"#include <{h}>\n");
            c.Append("#include <stddef.h>\n#define member_size(type, member) sizeof(((type *)0)->member)\n");
            c.Append("typedef long syscall_arg;\ntypedef long long_t;\ntypedef unsigned long ulong_t;\n");
            c.Append(CultureInfo.InvariantCulture, $"_Static_assert(sizeof({cName}) == {size}, \"{name}: size {size}\");\n");
            var declared = sizeOf.GetProperty(name)?.GetValue(null);
            c.Append(CultureInfo.InvariantCulture, $"_Static_assert(sizeof({cName}) == {declared ?? -1}, \"SizeOf.{name} = {declared}\");\n");

            foreach (var field in Calculator.Fields(type))
            {
                var fieldName = CFieldName(field.Name);
                if (fieldName is null || RenamedFields.Contains($"{name}.{fieldName}"))
                {
                    continue;
                }

                var offset = calculator.Offsets[(type, field.Name)];
                c.Append(CultureInfo.InvariantCulture, $"_Static_assert(offsetof({cName}, {fieldName}) == {offset}, \"{name}.{fieldName}: offset {offset}\");\n");
                if (!SkipSizeCheck.Contains($"{name}.{fieldName}"))
                {
                    var (fieldSize, _) = calculator.FieldLayout(field);
                    c.Append(CultureInfo.InvariantCulture, $"_Static_assert(member_size({cName}, {fieldName}) == {fieldSize}, \"{name}.{fieldName}: size {fieldSize}\");\n");
                }
            }

            File.WriteAllText(Path.Combine(outDir, name + ".c"), c.ToString());
        }
    }

    // As in StructTests.CFieldName.
    private static string? CFieldName(string fieldName) => fieldName switch
    {
        ['<', ..] => fieldName[1..fieldName.IndexOf('>', StringComparison.Ordinal)],
        ['_', '_', ..] => null,
        ['_', ..] => fieldName[1..],
        _ => fieldName,
    };

    /// <summary>The C layout rules of the Linux ABIs (natural alignment, capped by Pack).</summary>
    private sealed class Calculator(int pointerSize)
    {
        private readonly Dictionary<Type, (int Size, int Align)> _cache = [];

        public Dictionary<(Type, string), int> Offsets { get; } = [];

        public static IEnumerable<FieldInfo> Fields(Type type) =>
            type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic).OrderBy(f => f.MetadataToken);

        public (int Size, int Align) FieldLayout(FieldInfo field)
        {
            if (field.GetCustomAttribute<FixedBufferAttribute>() is { } buffer)
            {
                var (size, align) = Layout(buffer.ElementType);
                return (size * buffer.Length, align);
            }

            return Layout(field.FieldType);
        }

        public (int Size, int Align) Layout(Type type)
        {
            if (type.IsPointer || type == typeof(nint) || type == typeof(nuint) || type.IsFunctionPointer)
            {
                return (pointerSize, pointerSize);
            }

            if (type.IsEnum)
            {
                return Layout(Enum.GetUnderlyingType(type));
            }

            if (type.IsPrimitive)
            {
                var size = Marshal.SizeOf(type);
                // long/double are 8-byte aligned on every supported ABI (arm EABI included).
                return (size, size);
            }

            if (_cache.TryGetValue(type, out var cached))
            {
                return cached;
            }

            var layout = type.StructLayoutAttribute;
            var pack = layout?.Pack is > 0 ? layout.Pack : 64;
            int next = 0, maxAlign = 1, end = 0;
            foreach (var field in Fields(type))
            {
                var (size, align) = FieldLayout(field);
                align = Math.Min(align, pack);
                maxAlign = Math.Max(maxAlign, align);
                int offset;
                if (layout?.Value == LayoutKind.Explicit)
                {
                    offset = field.GetCustomAttribute<FieldOffsetAttribute>()!.Value;
                }
                else
                {
                    offset = (next + align - 1) / align * align;
                    next = offset + size;
                }

                end = Math.Max(end, offset + size);
                Offsets[(type, field.Name)] = offset;
            }

            var total = Math.Max(end, layout?.Size ?? 0);
            total = Math.Max(1, (total + maxAlign - 1) / maxAlign * maxAlign);
            return _cache[type] = (total, maxAlign);
        }
    }
}
