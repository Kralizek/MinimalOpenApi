using System.Linq;
using System.Linq.Expressions;
using System.Reflection;

using Microsoft.CodeAnalysis;

namespace MoaPackagingProbe;

/// <summary>Calls <c>RegisterPreCompilationSourceOutput</c> when the running compiler provides it.</summary>
internal static class PreCompilation
{
    private static readonly MethodInfo? Register = typeof(IncrementalGeneratorInitializationContext)
        .GetMethods()
        .FirstOrDefault(static m => m.Name == "RegisterPreCompilationSourceOutput"
            && m.IsGenericMethodDefinition
            && m.GetParameters().Length == 2
            && m.GetParameters()[0].ParameterType.IsGenericType
            && m.GetParameters()[0].ParameterType.GetGenericTypeDefinition() == typeof(IncrementalValueProvider<>));

    public static bool IsAvailable => Register is not null;

    /// <summary>
    /// Registers <paramref name="action"/> as a pre-compilation output. The context type
    /// (<c>PreCompilationSourceProductionContext</c>) is unknown at compile time, so the callback is
    /// adapted with an expression tree.
    /// </summary>
    public static bool TryRegister<T>(IncrementalGeneratorInitializationContext context, IncrementalValueProvider<T> source, System.Action<System.Action<string, string>, T> action)
    {
        if (Register is null)
        {
            return false;
        }

        var method = Register.MakeGenericMethod(typeof(T));
        var callbackType = method.GetParameters()[1].ParameterType;
        var contextType = callbackType.GetGenericArguments()[0];
        var addSource = contextType.GetMethod("AddSource", [typeof(string), typeof(string)]);
        if (addSource is null)
        {
            return false;
        }

        var spc = Expression.Parameter(contextType, "spc");
        var value = Expression.Parameter(typeof(T), "value");
        var hint = Expression.Parameter(typeof(string), "hint");
        var text = Expression.Parameter(typeof(string), "text");
        var add = Expression.Lambda<System.Action<string, string>>(Expression.Call(spc, addSource, hint, text), hint, text);
        var callback = Expression.Lambda(callbackType, Expression.Invoke(Expression.Constant(action), add, value), spc, value).Compile();
        method.Invoke(context, [source, callback]);
        return true;
    }
}