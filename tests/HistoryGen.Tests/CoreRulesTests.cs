using System.Reflection;
using HistoryGen.Core.World;

namespace HistoryGen.Tests;

/// <summary>Rules that keep every world the same on every computer.</summary>
public class CoreRulesTests
{
    private const BindingFlags Everything = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public
        | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;

    [Fact]
    public void Core_uses_no_floating_point()
    {
        var found = new List<string>();
        foreach (Type type in typeof(IntNoise).Assembly.GetTypes())
        {
            found.AddRange(type.GetFields(Everything).Where(f => IsFloat(f.FieldType)).Select(f => $"{type}.{f.Name}"));
            foreach (MethodBase method in type.GetMethods(Everything).Concat<MethodBase>(type.GetConstructors(Everything)))
            {
                IEnumerable<Type> used = method.GetParameters().Select(p => p.ParameterType)
                    .Concat(method.GetMethodBody()?.LocalVariables.Select(v => v.LocalType) ?? []);
                if (method is MethodInfo m)
                {
                    used = used.Append(m.ReturnType);
                }
                if (used.Any(IsFloat))
                {
                    found.Add($"{type}.{method.Name}");
                }
            }
        }
        Assert.Empty(found);
    }

    [Fact]
    public void Core_depends_on_nothing_but_dotnet() =>
        Assert.All(typeof(IntNoise).Assembly.GetReferencedAssemblies(),
            a => Assert.StartsWith("System.", a.Name));

    private static bool IsFloat(Type type)
    {
        Type t = type.IsByRef || type.IsArray ? type.GetElementType()! : type;
        return t == typeof(float) || t == typeof(double) || t == typeof(decimal) || t == typeof(Half)
            || t.IsGenericType && t.GetGenericArguments().Any(IsFloat);
    }
}
