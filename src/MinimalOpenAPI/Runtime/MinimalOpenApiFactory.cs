#if NET10_0_OR_GREATER
namespace MinimalOpenAPI;

/// <summary>
/// Implemented by a CLR type that a component schema is mapped to (<c>&lt;MinimalOpenApiType&gt;</c>) to control
/// how it is created from the authored contract, in place of MinimalOpenAPI's conventional construction.
/// </summary>
/// <remarks>
/// <para>
/// <typeparamref name="TInput"/> is a record that MinimalOpenAPI generates from the component schema, in the
/// project that declares the mapping, when the mapped type implements this interface: it is named
/// <c>{Schema}FactoryInput</c> and lives in the document's <c>Contracts</c> namespace. Its properties are the
/// schema's properties, typed as the generated transport binds them, and absent optional values are
/// <see langword="null"/>. The factory decides how they become the domain value, including defaults.
/// </para>
/// <para>
/// MinimalOpenAPI calls <see cref="Create"/> once per request and form path, when a multipart form contains the
/// mapped field and every property the schema requires: missing required properties are rejected with
/// <c>400 Bad Request</c> before the handler runs. <see cref="Create"/> performs the wire-to-domain conversion
/// only. It does not report validation errors; validate the created value with validation attributes and
/// <c>AddValidation()</c>. Exceptions it throws are not translated into client errors.
/// </para>
/// </remarks>
/// <typeparam name="TSelf">The mapped type.</typeparam>
/// <typeparam name="TInput">The generated input record of the mapped schema.</typeparam>
public interface IMinimalOpenApiFactory<TSelf, TInput>
    where TSelf : IMinimalOpenApiFactory<TSelf, TInput>
{
    /// <summary>Creates the mapped value from the authored contract's values.</summary>
    /// <param name="input">The values the request supplied for the mapped schema.</param>
    static abstract TSelf Create(TInput input);
}
#endif