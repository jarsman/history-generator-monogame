using System.Buffers.Binary;
using System.Reflection;
using System.Reflection.Emit;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

/// <summary>Rules that keep every world the same on every computer.</summary>
public class CoreRulesTests
{
    private const BindingFlags Everything = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
        | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    /// <summary>Every instruction there is, by its number.</summary>
    private static readonly Dictionary<short, OpCode> Instructions = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!).ToDictionary(o => o.Value);

    [Fact]
    public void Core_uses_no_floating_point() => Assert.Empty(typeof(IntNoise).Assembly.GetTypes().SelectMany(FloatsIn));

    /// <summary>The rule is only worth something if it sees a fraction that is gone again at once.</summary>
    [Fact]
    public void Floating_point_is_found_wherever_it_hides()
    {
        string[] hidden = [.. typeof(Hidden).GetMethods(Everything).Select(m => m.Name)];
        string[] found = [.. FloatsIn(typeof(Hidden)).Select(f => f.Split(' ')[0].Split('.')[^1]).Distinct()];
        Assert.Equal(hidden.Where(m => m != nameof(Hidden.Whole)).Order(), found.Order());
    }

    [Fact]
    public void Core_depends_on_nothing_but_dotnet() =>
        Assert.All(typeof(IntNoise).Assembly.GetReferencedAssemblies(),
            a => Assert.StartsWith("System.", a.Name));

    private static IEnumerable<string> FloatsIn(Type type)
    {
        foreach (FieldInfo field in type.GetFields(Everything).Where(f => IsFloat(f.FieldType)))
        {
            yield return $"{type}.{field.Name}";
        }
        foreach (MethodBase method in type.GetMethods(Everything).Concat<MethodBase>(type.GetConstructors(Everything)))
        {
            if (TypesOf(method).Concat(method.GetMethodBody()?.LocalVariables.Select(v => v.LocalType) ?? []).Any(IsFloat))
            {
                yield return $"{type}.{method.Name}";
            }
            foreach (string instruction in FloatInstructions(method))
            {
                yield return $"{type}.{method.Name} ({instruction})";
            }
        }
    }

    /// <summary>What a method does with fractions without keeping them, as in (int)(x * 0.7) or (int)Math.Sqrt(x).</summary>
    private static IEnumerable<string> FloatInstructions(MethodBase method)
    {
        byte[] code = method.GetMethodBody()?.GetILAsByteArray() ?? [];
        for (int at = 0; at < code.Length;)
        {
            // An instruction has one byte, or two of which the first is 0xFE.
            short number = code[at] == 0xFE ? unchecked((short)(0xFE00 | code[at + 1])) : code[at];
            OpCode instruction = Instructions[number];
            at += instruction.Size;
            // ldc.r8, conv.r4, conv.r.un, ldelem.r8 and so on
            if (instruction.Name!.Split('.').Any(part => part is "r" or "r4" or "r8"))
            {
                yield return instruction.Name;
            }
            else if (instruction.OperandType is OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok
                && Resolve(method, BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(at))) is { } used && UsesFloat(used))
            {
                yield return $"{used.DeclaringType}.{used.Name}";
            }
            at += instruction.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + 4 * BinaryPrimitives.ReadInt32LittleEndian(code.AsSpan(at)),
                _ => 4,
            };
        }
    }

    private static MemberInfo? Resolve(MethodBase method, int token) => method.Module.ResolveMember(
        token, method.DeclaringType!.GetGenericArguments(), method.IsGenericMethod ? method.GetGenericArguments() : null);

    private static bool UsesFloat(MemberInfo member) => member switch
    {
        Type type => IsFloat(type),
        FieldInfo field => IsFloat(field.FieldType) || IsFloat(field.DeclaringType!),
        MethodBase method => TypesOf(method).Append(method.DeclaringType!).Any(IsFloat),
        _ => false,
    };

    private static IEnumerable<Type> TypesOf(MethodBase method)
    {
        IEnumerable<Type> types = method.GetParameters().Select(p => p.ParameterType);
        types = method.IsGenericMethod ? types.Concat(method.GetGenericArguments()) : types;
        return method is MethodInfo { ReturnType: var result } ? types.Append(result) : types;
    }

    private static bool IsFloat(Type type)
    {
        Type t = type.IsByRef || type.IsArray ? type.GetElementType()! : type;
        return t == typeof(float) || t == typeof(double) || t == typeof(decimal) || t == typeof(Half)
            || t.IsGenericType && t.GetGenericArguments().Any(IsFloat);
    }

    private static class Hidden
    {
        public static int Literal(int x) => (int)(x * 0.7);

        public static int Root(int x) => (int)Math.Sqrt(x);

        public static int Mean(int[] x) => (int)x.Average();

        public static int Money(int x) => (int)(x * 0.7m);

        public static bool Text(string x) => float.TryParse(x, out _);

        public static int Whole(int x) => x * 7 / 10;
    }
}
