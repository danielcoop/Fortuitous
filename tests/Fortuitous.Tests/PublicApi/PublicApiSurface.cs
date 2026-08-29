using System.Reflection;
using System.Text;

namespace Fortuitous.Tests.PublicApi;

/// <summary>
/// Renders an assembly's public surface as stable, sorted text.
/// </summary>
/// <remarks>
/// The output is deliberately shallow — signatures only, no bodies, no attributes beyond what
/// changes the contract — because the file exists to be <i>read in a diff</i>. A listing nobody
/// reviews is a listing that gets regenerated on sight.
/// <para>
/// Ordering is ordinal and total, so the file never churns on member reordering in source or on
/// whatever order reflection happens to hand things back.
/// </para>
/// </remarks>
internal static class PublicApiSurface
{
    internal static string Render(Assembly assembly)
    {
        var text = new StringBuilder();

        text.Append("# Public API of ").Append(assembly.GetName().Name).Append('\n');
        text.Append("#\n");
        text.Append("# Everything listed here is a permanent v1 commitment. A line removed or\n");
        text.Append("# changed is a breaking change; a line added is a new commitment.\n");
        text.Append("# Regenerate with FORTUITOUS_REGENERATE_PUBLIC_API=1 once the change is intended.\n");

        var types = assembly.GetExportedTypes()
            .Where(type => !type.IsNested)
            .Select(Describe)
            .OrderBy(entry => entry.Header, StringComparer.Ordinal)
            .ToList();

        foreach (var entry in types)
        {
            text.Append('\n').Append(entry.Header).Append('\n');

            foreach (var member in entry.Members)
            {
                text.Append("    ").Append(member).Append('\n');
            }
        }

        return text.ToString();
    }

    private static (string Header, IReadOnlyList<string> Members) Describe(Type type)
    {
        var members = new List<string>();

        foreach (var member in type.GetMembers(
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly))
        {
            var rendered = RenderMember(type, member);

            if (rendered is not null)
            {
                members.Add(rendered);
            }
        }

        foreach (var nested in type.GetNestedTypes(BindingFlags.Public))
        {
            members.Add("nested type " + Name(nested));
        }

        members.Sort(StringComparer.Ordinal);
        return (Header(type), members);
    }

    private static string Header(Type type)
    {
        var kind = type.IsEnum ? "enum"
            : type.IsInterface ? "interface"
            : type.IsValueType ? "struct"
            : type.IsAbstract && type.IsSealed ? "static class"
            : type.IsAbstract ? "abstract class"
            : type.IsSealed ? "sealed class"
            : "class";

        var bases = new List<string>();

        if (type.BaseType is { } baseType
            && baseType != typeof(object)
            && baseType != typeof(ValueType)
            && baseType != typeof(Enum))
        {
            bases.Add(Name(baseType));
        }

        // Only interfaces this type declares itself; inherited ones would make every subclass
        // restate its base's contract.
        var inherited = type.BaseType?.GetInterfaces() ?? Type.EmptyTypes;

        foreach (var contract in type.GetInterfaces().Where(i => !inherited.Contains(i)).OrderBy(Name, StringComparer.Ordinal))
        {
            bases.Add(Name(contract));
        }

        var suffix = bases.Count == 0 ? string.Empty : " : " + string.Join(", ", bases);
        return $"{kind} {type.FullName}{suffix}";
    }

    private static string? RenderMember(Type type, MemberInfo member) => member switch
    {
        // Accessors and operators surface through their property or as named methods; rendering
        // both would double every property.
        MethodInfo { IsSpecialName: true } method when method.Name.StartsWith("get_", StringComparison.Ordinal)
            || method.Name.StartsWith("set_", StringComparison.Ordinal)
            || method.Name.StartsWith("add_", StringComparison.Ordinal)
            || method.Name.StartsWith("remove_", StringComparison.Ordinal) => null,

        // An enum's backing `value__` field is public and instance; only the literals are API.
        FieldInfo { IsLiteral: false } when type.IsEnum => null,
        FieldInfo field when type.IsEnum => $"{field.Name} = {Convert.ToInt64(field.GetRawConstantValue())}",
        FieldInfo field => $"field {Name(field.FieldType)} {field.Name}{(field.IsStatic ? " (static)" : string.Empty)}",

        PropertyInfo property =>
            $"property {Name(property.PropertyType)} {property.Name} " +
            $"{{ {(property.GetGetMethod() is not null ? "get; " : string.Empty)}" +
            $"{(property.GetSetMethod() is not null ? "set; " : string.Empty)}}}" +
            (property.GetAccessors().Any(a => a.IsStatic) ? " (static)" : string.Empty),

        ConstructorInfo constructor => $".ctor({Parameters(constructor)})",

        MethodInfo method =>
            $"{(method.IsStatic ? "static " : string.Empty)}{Name(method.ReturnType)} {method.Name}({Parameters(method)})",

        _ => null,
    };

    private static string Parameters(MethodBase method) =>
        string.Join(", ", method.GetParameters().Select(p =>
            $"{(p.IsDefined(typeof(ParamArrayAttribute)) ? "params " : string.Empty)}" +
            $"{Name(p.ParameterType)} {p.Name}{(p.HasDefaultValue ? " = default" : string.Empty)}"));

    private static string Name(Type type)
    {
        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return Name(underlying) + "?";
        }

        if (type.IsGenericType)
        {
            var stem = type.Name.Substring(0, type.Name.IndexOf('`'));
            return $"{stem}<{string.Join(", ", type.GetGenericArguments().Select(Name))}>";
        }

        return type switch
        {
            _ when type == typeof(void) => "void",
            _ when type == typeof(bool) => "bool",
            _ when type == typeof(int) => "int",
            _ when type == typeof(uint) => "uint",
            _ when type == typeof(long) => "long",
            _ when type == typeof(ulong) => "ulong",
            _ when type == typeof(string) => "string",
            _ when type == typeof(object) => "object",
            _ when type.IsArray => Name(type.GetElementType()!) + "[]",
            _ => type.Namespace is null || type.Namespace.StartsWith("System", StringComparison.Ordinal)
                ? type.Name
                : type.FullName!,
        };
    }
}
