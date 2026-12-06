#if NET10_0_OR_GREATER
namespace MinimalOpenAPI;

/// <summary>
/// Implemented by a CLR type that a component schema is mapped to (<c>&lt;MinimalOpenApiType&gt;</c>) to control
/// how it is created from the authored contract, in place of MinimalOpenAPI's conventional construction.
/// </summary>
/// <remarks>
/// <para>
/// <typeparamref name="TInput"/> depends on the shape of the mapped component schema:
/// </para>
/// <list type="bullet">
/// <item><description>
/// An object schema: a record that MinimalOpenAPI generates from the schema, in the project that declares the
/// mapping, when the mapped type implements this interface. It is named <c>{Schema}FactoryInput</c> and lives in the
/// document's <c>Contracts</c> namespace. Its properties are the schema's properties, typed as the generated transport
/// binds them, and absent optional values are <see langword="null"/>.
/// </description></item>
/// <item><description>
/// An array schema of scalars, enums or strings (a primitive collection): the bound items, as an array of the item
/// type (for example <c>int[]</c>), or a type an array converts to implicitly (<c>IEnumerable&lt;T&gt;</c>,
/// <c>IReadOnlyList&lt;T&gt;</c>, <c>IReadOnlyCollection&lt;T&gt;</c>, <c>IList&lt;T&gt;</c>, <c>ICollection&lt;T&gt;</c>).
/// An absent field is not created; a present one passes its items.
/// </description></item>
/// </list>
/// <para>
/// When a type implements this interface for several inputs, MinimalOpenAPI uses the implementation whose input is the
/// one above; an object schema's generated input is matched exactly, and a collection prefers the exact array type.
/// If no implementation, or more than one, matches, the form falls back to the framework's complex form mapper
/// (warning MOA029 in Native AOT and trimmed builds).
/// </para>
/// <para>
/// MinimalOpenAPI calls <see cref="Create"/> at most once per request and form path, when a multipart form contains
/// the mapped field and every property the schema requires: missing required properties are rejected with
/// <c>400 Bad Request</c> before the handler runs, and <see cref="Create"/> is not called with them, also when a
/// filter reads the handler's arguments first. The factory decides how the values become the domain value, including
/// defaults. <see cref="Create"/> performs the wire-to-domain conversion only. It does not report validation errors;
/// validate the created value with validation attributes and <c>AddValidation()</c>. Exceptions it throws propagate
/// and are not translated into client errors.
/// </para>
/// </remarks>
/// <typeparam name="TSelf">The mapped type.</typeparam>
/// <typeparam name="TInput">The generated input record of a mapped object schema, or the item array of a mapped primitive collection.</typeparam>
public interface IMinimalOpenApiFactory<TSelf, TInput>
    where TSelf : IMinimalOpenApiFactory<TSelf, TInput>
{
    /// <summary>Creates the mapped value from the authored contract's values.</summary>
    /// <param name="input">The values the request supplied for the mapped schema.</param>
    static abstract TSelf Create(TInput input);
}
#endif