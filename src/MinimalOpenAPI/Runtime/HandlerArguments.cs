#if NET10_0_OR_GREATER
using Microsoft.AspNetCore.Http;

namespace MinimalOpenAPI;

/// <summary>
/// Implemented by the types the generated endpoint mapping binds in place of a handler argument, and
/// projects to that argument before invoking the handler.
/// </summary>
/// <remarks>
/// Operations whose route, query, header or cookie inputs include generated enums bind them with codec
/// adapters, through an internal binding model of the handler's <c>Parameters</c> record, and operations
/// with a multipart body bind the form field by field through an internal binding model of the handler's
/// <c>Request</c> record. Endpoint filters therefore observe those binding types in
/// <see cref="EndpointFilterInvocationContext.Arguments"/>. Use
/// <see cref="HandlerArgumentExtensions.GetHandlerArgument{T}"/> to read the handler's argument either way.
/// </remarks>
/// <typeparam name="T">The handler's argument type.</typeparam>
public interface IHandlerArgument<out T>
{
    /// <summary>Returns the handler argument this bound value stands for.</summary>
    T ToHandlerArgument();
}

/// <summary>Endpoint filter helpers for generated MinimalOpenAPI endpoints.</summary>
public static class HandlerArgumentExtensions
{
    /// <summary>
    /// Returns the argument at <paramref name="index"/> as the generated handler receives it: the bound
    /// value itself, or the projection of a binding type (see <see cref="IHandlerArgument{T}"/>).
    /// </summary>
    /// <remarks>
    /// A projection is a new value: changing it does not change what the handler receives. Replace
    /// <see cref="EndpointFilterInvocationContext.GetArgument{T}(int)"/> with this method in filters that
    /// read generated enums, <c>Parameters</c> or multipart <c>Request</c> records.
    /// </remarks>
    /// <exception cref="InvalidCastException">The argument is neither a <typeparamref name="T"/> nor a binding type for it.</exception>
    public static T GetHandlerArgument<T>(this EndpointFilterInvocationContext context, int index)
    {
        ArgumentNullException.ThrowIfNull(context);

        return context.Arguments[index] switch
        {
            T value => value,
            IHandlerArgument<T> bound => bound.ToHandlerArgument(),
            null => default!,
            var other => throw new InvalidCastException(
                $"The argument at index {index} is a '{other.GetType()}', not a '{typeof(T)}' or a binding type for it."),
        };
    }
}
#endif