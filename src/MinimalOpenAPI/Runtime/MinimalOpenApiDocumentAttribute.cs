#if NET10_0_OR_GREATER
using System.ComponentModel;

namespace MinimalOpenAPI;

/// <summary>
/// Identifies the generated entry point of an OpenAPI document declared in this assembly.
/// <para>
/// The MinimalOpenAPI source generator applies this attribute once per <c>&lt;OpenApi&gt;</c> document.
/// When the generator runs in a project that references this assembly (for example a web host
/// referencing a contracts class library), it reads these attributes at build time and registers
/// every referenced document before the application starts, so <c>AddMinimalOpenApi()</c>,
/// <c>MapMinimalOpenApiEndpoints()</c> and <c>MapOpenApiSchemas()</c> include it without any
/// runtime assembly scanning.
/// </para>
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true, Inherited = false)]
public sealed class MinimalOpenApiDocumentAttribute : Attribute
{
    /// <summary>Creates the attribute for the given generated entry-point type.</summary>
    /// <param name="entryPoint">
    /// The generated static class exposing a public static parameterless <c>Register()</c> method.
    /// </param>
    public MinimalOpenApiDocumentAttribute(Type entryPoint) => EntryPoint = entryPoint;

    /// <summary>The generated static class exposing <c>Register()</c>.</summary>
    public Type EntryPoint { get; }

    /// <summary>
    /// The generated handler base classes of this document that have no implementation in this
    /// assembly. A class library leaves them to the application that references it, which reports
    /// MOA001 for each one at build time.
    /// </summary>
    public Type[] UnimplementedHandlers { get; set; } = [];

    /// <summary>
    /// The generated endpoint configuration base classes of this document that are implemented in
    /// this assembly, so referencing projects can report a second implementation (MOA003).
    /// </summary>
    public Type[] ImplementedConfigurations { get; set; } = [];

    /// <summary>
    /// Why this document's endpoints, as compiled into this assembly, cannot run under Native AOT or trimming,
    /// or <see langword="null"/> when nothing prevents it. A referencing application that publishes with
    /// Native AOT or trimming reports MOA028 for each document with a limitation.
    /// </summary>
    public string? NativeAotLimitation { get; set; }

    /// <summary>
    /// <see langword="true"/> when the library that compiled this document recorded that nothing prevents its
    /// endpoints from running under Native AOT or trimming. A document with neither this marker nor a
    /// <see cref="NativeAotLimitation"/> was compiled by an earlier MinimalOpenAPI release whose compatibility is
    /// unknown; a referencing application that publishes with Native AOT or trimming reports MOA028 for it too.
    /// </summary>
    public bool NativeAotCompatible { get; set; }
}
#endif