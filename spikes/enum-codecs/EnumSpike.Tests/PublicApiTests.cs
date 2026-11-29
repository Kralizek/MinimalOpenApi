using System.Reflection;
using System.Text;

namespace EnumSpike.Tests;

/// <summary>Dumps the public surface generated for the probe contract (#141 §8) so modes can be diffed.</summary>
[TestFixture]
public class PublicApiTests
{
    [Test]
    public void Dump_generated_public_api()
    {
        var types = typeof(Handlers).Assembly.GetExportedTypes()
            .Where(t => t.Namespace?.StartsWith("EnumSpike.Tests.Probe", StringComparison.Ordinal) == true)
            .OrderBy(t => t.FullName, StringComparer.Ordinal);
        var sb = new StringBuilder();
        foreach (var type in types)
        {
            var kind = type.IsEnum ? "enum" : type.IsValueType ? "struct" : type.IsInterface ? "interface" : type.IsAbstract && type.IsSealed ? "static class" : "class";
            sb.AppendLine($"{kind} {type.FullName} : {type.BaseType?.Name} [{string.Join(",", type.GetInterfaces().Select(i => i.Name).OrderBy(x => x))}]");
            foreach (var attribute in type.GetCustomAttributesData().Where(a => a.AttributeType.Namespace!.StartsWith("System.Text.Json")))
                sb.AppendLine($"  @{attribute.AttributeType.Name}({string.Join(",", attribute.ConstructorArguments.Select(a => a.Value is Type t ? t.Name : a.Value).Concat(attribute.NamedArguments.Select(n => n.MemberName + "=" + (n.TypedValue.Value is Type nt ? nt.Name : n.TypedValue.Value))))})");
            if (type.IsEnum)
            {
                foreach (var field in type.GetFields(BindingFlags.Public | BindingFlags.Static))
                {
                    var names = string.Join(",", field.GetCustomAttributesData().Select(a => a.AttributeType.Name + "(" + string.Join(",", a.ConstructorArguments.Select(c => c.Value)) + ")"));
                    sb.AppendLine($"  {field.Name} = {System.Convert.ToInt64(field.GetRawConstantValue())} {names}");
                }

                continue;
            }

            foreach (var member in type.GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
                         .Select(Describe).Where(x => x is not null).OrderBy(x => x, StringComparer.Ordinal))
                sb.AppendLine("  " + member);
        }

        var path = Path.Combine(Matrix.ResultsDirectory(), $"api-{Mode.Name}.txt");
        File.WriteAllText(path, sb.ToString());
        TestContext.Out.WriteLine($"wrote {path}");
    }

    private static string? Describe(MemberInfo member) => member switch
    {
        MethodInfo { IsSpecialName: true } => null,
        MethodInfo m => $"{(m.IsStatic ? "static " : "")}{(m.IsVirtual ? "virtual " : "")}{Name(m.ReturnType)} {m.Name}({string.Join(", ", m.GetParameters().Select(p => Name(p.ParameterType) + " " + p.Name))})",
        PropertyInfo p => $"{Name(p.PropertyType)} {p.Name} {{{(p.CanRead ? " get;" : "")}{(p.SetMethod is { IsPublic: true } s ? (s.ReturnParameter.GetRequiredCustomModifiers().Any(t => t.Name == "IsExternalInit") ? " init;" : " set;") : "")} }}",
        ConstructorInfo c => $".ctor({string.Join(", ", c.GetParameters().Select(p => Name(p.ParameterType) + " " + p.Name))})",
        FieldInfo f => $"field {Name(f.FieldType)} {f.Name}",
        Type t => $"nested {t.Name}",
        _ => member.ToString(),
    };

    private static string Name(Type type) => type.IsGenericType
        ? $"{type.Name[..type.Name.IndexOf('`')]}<{string.Join(",", type.GetGenericArguments().Select(Name))}>"
        : type.Name;
}

internal sealed class Handlers;
