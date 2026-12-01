using System.Linq.Expressions;
using System.Reflection;

using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>
/// Compatibility layer for Roslyn's pre-compilation source output (<c>RegisterPreCompilationSourceOutput</c>,
/// Roslyn 5.9 and later, experimental: RSEXPERIMENTAL007, https://github.com/dotnet/roslyn/issues/83089).
/// </summary>
/// <remarks>
/// <para>
/// The generator is compiled against the oldest supported Roslyn, which does not have the API. It is bound by
/// reflection against the compiler that actually loads the generator, so one analyzer assembly works in every
/// host: compilers with the API get the two-phase orchestration, older ones (older SDKs, IDEs that bundle an
/// older compiler) get the single-phase orchestration.
/// </para>
/// <para>
/// Sources added through the pre-compilation output are part of the compilation that other source generators
/// see, such as ASP.NET Core's Request Delegate Generator and the System.Text.Json source generator. That
/// output may depend only on additional files, analyzer config options, parse options and metadata
/// references, and it cannot report diagnostics.
/// </para>
/// <para>
/// Every reflection lookup is checked: an API that was renamed or changed shape counts as unavailable, and
/// the generator falls back to the single-phase orchestration rather than failing to load.
/// </para>
/// </remarks>
internal static class PreCompilationSupport
{
    private const string RegisterMethodName = "RegisterPreCompilationSourceOutput";

    private static readonly MethodInfo? RegisterMethod = FindRegisterMethod();

    /// <summary>Whether the compiler hosting the generator provides the pre-compilation source output.</summary>
    public static bool IsAvailable => RegisterMethod is not null;

    /// <summary>
    /// Registers <paramref name="action"/> as a pre-compilation source output of <paramref name="source"/>.
    /// The action receives a callback that adds a source (hint name, text). Returns <see langword="false"/>,
    /// registering nothing, when the compiler does not provide the API.
    /// </summary>
    public static bool TryRegister<T>(
        IncrementalGeneratorInitializationContext context,
        IncrementalValueProvider<T> source,
        Action<Action<string, string>, T> action)
    {
        if (RegisterMethod is null)
            return false;

        Delegate callback;
        MethodInfo method;
        try
        {
            method = RegisterMethod.MakeGenericMethod(typeof(T));
            var callbackType = method.GetParameters()[1].ParameterType;
            var contextType = callbackType.GetGenericArguments()[0];
            var addSource = contextType.GetMethod("AddSource", [typeof(string), typeof(string)]);
            if (addSource is null)
                return false;

            // (PreCompilationSourceProductionContext context, T value) => action((hint, text) => context.AddSource(hint, text), value)
            var contextParameter = Expression.Parameter(contextType, "context");
            var valueParameter = Expression.Parameter(typeof(T), "value");
            var hintParameter = Expression.Parameter(typeof(string), "hintName");
            var textParameter = Expression.Parameter(typeof(string), "text");
            var add = Expression.Lambda<Action<string, string>>(
                Expression.Call(contextParameter, addSource, hintParameter, textParameter),
                hintParameter,
                textParameter);
            callback = Expression.Lambda(
                callbackType,
                Expression.Invoke(Expression.Constant(action), add, valueParameter),
                contextParameter,
                valueParameter).Compile();
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or NotSupportedException)
        {
            return false;
        }

        // Exceptions thrown by the registration itself are real failures and must surface.
        try
        {
            method.Invoke(context, [source, callback]);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }

        return true;
    }

    /// <summary>
    /// <c>void RegisterPreCompilationSourceOutput&lt;TSource&gt;(IncrementalValueProvider&lt;TSource&gt;,
    /// Action&lt;PreCompilationSourceProductionContext, TSource&gt;)</c>.
    /// </summary>
    private static MethodInfo? FindRegisterMethod()
    {
        try
        {
            return typeof(IncrementalGeneratorInitializationContext)
                .GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(static m =>
                    m.Name == RegisterMethodName
                    && m.IsGenericMethodDefinition
                    && m.GetGenericArguments().Length == 1
                    && m.ReturnType == typeof(void)
                    && m.GetParameters() is [var source, var action]
                    && source.ParameterType.IsGenericType
                    && source.ParameterType.GetGenericTypeDefinition() == typeof(IncrementalValueProvider<>)
                    && action.ParameterType.IsGenericType
                    && action.ParameterType.GetGenericTypeDefinition() == typeof(Action<,>));
        }
        catch (Exception ex) when (ex is TypeLoadException or NotSupportedException)
        {
            return null;
        }
    }
}