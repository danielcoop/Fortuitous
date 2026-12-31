using System.Reflection;
using Fortuitous.Cards;
using Fortuitous.Scenarios;

namespace Fortuitous.Tests.Guards;

/// <summary>
/// No public member of core or Scenarios takes or returns a raw string where a typed value belongs
/// (ARCHITECTURE §3.1).
/// </summary>
/// <remarks>
/// A string overload is easy to add and permanent once shipped. Every string left in the public API
/// is listed here with the reason for it, and a new one fails until it is added to the list.
/// Operators are checked too, because an implicit conversion from string would have the same
/// effect.
/// </remarks>
public class NoRawStringAuditTests
{
    /// <summary>Parameters that are meant to be text, by name.</summary>
    private static readonly string[] AllowedParameters =
    {
        "value",          // the constructor of a value type
        "name",           // display names, and labels for pools, slots and packs
        "contentId",      // recorded and never read (§5.4)
        "code",           // diagnostics
        "message",
        "slotName",       // Scenarios assertions about the labels above
        "poolName",
    };

    /// <summary>Members that are meant to return text.</summary>
    private static readonly string[] AllowedReturns =
    {
        "ToString", "Value", "Name", "AlgorithmId", "ContentId", "SlotName", "PoolName", "Code", "Message",
    };

    [Fact]
    public void Strings_enter_only_where_they_are_listed()
    {
        const BindingFlags declared =
            BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        var offenders = new List<string>();

        foreach (var type in new[] { typeof(CardId).Assembly, typeof(OpeningResultAssert).Assembly }
            .SelectMany(assembly => assembly.GetExportedTypes()))
        {
            foreach (var method in type.GetMethods(declared).Cast<MethodBase>().Concat(type.GetConstructors(declared)))
            {
                offenders.AddRange(method.GetParameters()
                    .Where(p => MentionsString(p.ParameterType) && !AllowedParameters.Contains(p.Name))
                    .Select(p => $"{type.Name}.{method.Name}({p.Name})"));

                if (method is MethodInfo { IsSpecialName: false } returning
                    && MentionsString(returning.ReturnType)
                    && !AllowedReturns.Contains(method.Name))
                {
                    offenders.Add($"{type.Name}.{method.Name} returns a string");
                }

                if (method.Name is "op_Implicit" or "op_Explicit")
                {
                    offenders.Add($"{type.Name} declares a conversion operator");
                }
            }

            offenders.AddRange(type.GetProperties(declared)
                .Where(p => MentionsString(p.PropertyType) && !AllowedReturns.Contains(p.Name))
                .Select(p => $"{type.Name}.{p.Name}"));
        }

        Assert.True(offenders.Count == 0, "Raw strings in the public surface: " + string.Join("; ", offenders));
    }

    private static bool MentionsString(Type type) =>
        type == typeof(string)
        || (type.HasElementType && MentionsString(type.GetElementType()!))
        || (type.IsGenericType && type.GetGenericArguments().Any(MentionsString));
}
