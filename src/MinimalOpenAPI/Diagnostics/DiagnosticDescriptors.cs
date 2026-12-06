using Microsoft.CodeAnalysis;

namespace MinimalOpenAPI.Generator.Diagnostics;

internal static class DiagnosticDescriptors
{
    private const string Category = "MinimalOpenAPI";

    /// <summary>No concrete implementation found for a generated handler base class.</summary>
    public static readonly DiagnosticDescriptor MissingHandlerImplementation = new(
        id: "MOA001",
        title: "Missing handler implementation",
        messageFormat: "No concrete implementation of '{0}' was found{1}. The default implementation will throw NotImplementedException at runtime. Create a class that inherits from '{0}' to provide a real implementation.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>An Endpoints-only document has no (or an ambiguous) referenced Contracts layer.</summary>
    public static readonly DiagnosticDescriptor MissingReferencedContracts = new(
        id: "MOA020",
        title: "Missing referenced contracts",
        messageFormat: "OpenAPI document '{0}' generates only Endpoints, but {1}. Reference exactly one project that generates its Contracts from the same document, or add Contracts to the OpenApi item's Generate metadata.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>The referenced Contracts layer was generated from a different version of the document.</summary>
    public static readonly DiagnosticDescriptor ReferencedContractsMismatch = new(
        id: "MOA021",
        title: "Referenced contracts generated from a different document",
        messageFormat: "The Contracts of OpenAPI document '{0}' in referenced assembly '{1}' were generated from a different version of the document or with a different ReadWriteSchemaHandling. Generate both from the same document and settings.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>The Generate metadata of an OpenApi item is invalid.</summary>
    public static readonly DiagnosticDescriptor InvalidGenerateValue = new(
        id: "MOA022",
        title: "Invalid Generate value",
        messageFormat: "OpenApi item '{0}' has Generate='{1}'. Valid values are 'Contracts', 'Endpoints', or both separated by ';'.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>More than one concrete implementation found for a generated handler base class.</summary>
    public static readonly DiagnosticDescriptor DuplicateHandlerImplementation = new(
        id: "MOA002",
        title: "Duplicate handler implementations",
        messageFormat: "Multiple implementations of '{0}' were found: {1}. Exactly one implementation is required.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>More than one concrete implementation found for a generated endpoint configuration base class.</summary>
    public static readonly DiagnosticDescriptor DuplicateEndpointConfigurationImplementation = new(
        id: "MOA003",
        title: "Duplicate endpoint configuration implementations",
        messageFormat: "Multiple implementations of '{0}' were found: {1}. At most one implementation is allowed.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>The OpenAPI file could not be parsed.</summary>
    public static readonly DiagnosticDescriptor ParseError = new(
        id: "MOA004",
        title: "OpenAPI parse error",
        messageFormat: "Failed to parse OpenAPI file '{0}': {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>The OpenAPI file has an unsupported extension.</summary>
    public static readonly DiagnosticDescriptor UnsupportedFileExtension = new(
        id: "MOA005",
        title: "Unsupported OpenAPI file extension",
        messageFormat: "No parser is available for the file extension '{0}' (file: '{1}'). Supported extensions are: .yaml, .yml, .json.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>The OpenAPI document's <c>openapi</c> version field is absent or unrecognised.</summary>
    public static readonly DiagnosticDescriptor UnknownOpenApiVersion = new(
        id: "MOA006",
        title: "Unknown OpenAPI version",
        messageFormat: "The 'openapi' version field in '{0}' is absent or unrecognised. Supported versions are 3.0.x and 3.1.x. Code will still be generated but behaviour may be incorrect for unsupported versions.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>Flattening <c>allOf</c> produced incompatible property types.</summary>
    public static readonly DiagnosticDescriptor AllOfPropertyConflict = new(
        id: "MOA007",
        title: "Conflicting allOf property definitions",
        messageFormat: "Schema '{0}' has incompatible 'allOf' definitions for property '{1}'. Falling back to 'JsonElement'.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>A parameter <c>$ref</c> in an operation's parameters array could not be resolved.</summary>
    public static readonly DiagnosticDescriptor UnresolvedParameterReference = new(
        id: "MOA008",
        title: "Unresolved parameter reference",
        messageFormat: "Parameter reference '{0}' in operation '{1}' could not be resolved. Only local references of the form '#/components/parameters/{{name}}' are supported.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>Multiple OpenAPI files resolve to the same generated spec name.</summary>
    public static readonly DiagnosticDescriptor DuplicateSpecName = new(
        id: "MOA009",
        title: "Duplicate OpenAPI spec name",
        messageFormat: "Multiple OpenAPI files resolve to the spec name '{0}'. Set the Namespace metadata on one or more <OpenApi> items to provide unique generated namespaces. Conflicting files: {1}.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>The <c>ReadWriteSchemaHandling</c> item metadata contains an unsupported value.</summary>
    public static readonly DiagnosticDescriptor InvalidReadWriteSchemaHandling = new(
        id: "MOA010",
        title: "Invalid ReadWriteSchemaHandling value",
        messageFormat: "OpenApi item '{0}' has ReadWriteSchemaHandling='{1}'. Supported values are Ignore, Auto, Split.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>A <c>multipart/form-data</c> property has a shape that cannot be bound via form binding.</summary>
    public static readonly DiagnosticDescriptor UnsupportedMultipartFormShape = new(
        id: "MOA011",
        title: "Unsupported multipart/form-data field shape",
        messageFormat: "Multipart form-data property '{0}' in form record '{1}' has an unsupported shape for form binding. Only scalars, IFormFile (string/binary), IReadOnlyList<IFormFile> (array of binary), and nested object types are supported. This property has been omitted from the generated form DTO.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// Two or more schema names normalise to the same generated C# type name.
    /// </summary>
    public static readonly DiagnosticDescriptor SchemaNameCollision = new(
        id: "MOA012",
        title: "Schema name collision",
        messageFormat: "The schema names {0} all normalise to the generated C# type name '{1}'. Rename one or more of the schemas so each produces a unique type name.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>A schema name cannot be normalised to any valid C# identifier.</summary>
    public static readonly DiagnosticDescriptor UnnormalisableSchemaName = new(
        id: "MOA013",
        title: "Unnormalisable schema name",
        messageFormat: "The schema name '{0}' cannot be normalised to a valid C# identifier. Rename the schema to use letters and digits with optional separators (., -, _).",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// A derived C# type name (scoped variant or inline property type) collides with an
    /// already-generated type from a different component schema.
    /// </summary>
    public static readonly DiagnosticDescriptor GeneratedSymbolCollision = new(
        id: "MOA014",
        title: "Generated symbol collision",
        messageFormat: "The derived C# type name '{0}' conflicts with an already-generated type. This occurs when a schema name variant (e.g. a Request/Response scope suffix or an inline property type) produces the same identifier as an existing component schema. Rename one of the conflicting schemas to avoid duplicate type declarations.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>A MinimalOpenApiType item is invalid (missing metadata, unknown document or schema, duplicate).</summary>
    public static readonly DiagnosticDescriptor InvalidTypeMappingConfiguration = new(
        id: "MOA023",
        title: "Invalid type mapping configuration",
        messageFormat: "{0}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>The ClrType of a MinimalOpenApiType item cannot be resolved.</summary>
    public static readonly DiagnosticDescriptor UnresolvedClrType = new(
        id: "MOA024",
        title: "Unresolved CLR type",
        messageFormat: "MinimalOpenApiType '{0}' maps to ClrType '{1}', which {2}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public static readonly DiagnosticDescriptor InvalidHandlerResponseConfiguration = new(
        id: "MOA015",
        title: "Invalid handler response configuration",
        messageFormat: "{0}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>Multiple operations in the same OpenAPI document share an operation ID.</summary>
    public static readonly DiagnosticDescriptor DuplicateOperationId = new(
        id: "MOA016",
        title: "Duplicate operation ID",
        messageFormat: "OperationId '{0}' is duplicated in OpenAPI document '{1}'. Operation IDs must be unique within a document.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>A schema reference does not resolve to a local component schema.</summary>
    public static readonly DiagnosticDescriptor UnresolvedSchemaReference = new(
        id: "MOA017",
        title: "Unresolved or unsupported schema reference",
        messageFormat: "Schema reference '{0}' in '{1}' could not be resolved. MinimalOpenAPI supports only references to schemas declared in the same document under components/schemas; external and remote schema references are not supported.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// A response declares content, but none of its media types is supported, so the generated
    /// result and endpoint metadata describe the response without a body.
    /// </summary>
    public static readonly DiagnosticDescriptor UnsupportedResponseContentType = new(
        id: "MOA018",
        title: "Unsupported response media type",
        messageFormat: "Response '{0}' of operation '{1}' declares only unsupported media types ({2}). The generated handler result and endpoint metadata describe this response without a body. Supported response media types are application/json, application/problem+json, and binary/file media types such as application/octet-stream, application/pdf, image/*, audio/* and video/*.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>A response <c>$ref</c> does not resolve to a response declared under <c>components/responses</c>.</summary>
    public static readonly DiagnosticDescriptor UnresolvedResponseReference = new(
        id: "MOA019",
        title: "Unresolved response reference",
        messageFormat: "Response reference '{0}' for response '{1}' of operation '{2}' could not be resolved. Only local references of the form '#/components/responses/{{name}}' are supported, including chains of them; external and cyclic response references are not supported.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>A schema union cannot be represented without changing or guessing its wire shape.</summary>
    public static readonly DiagnosticDescriptor UnsupportedUnionSchema = new(
        id: "MOA025",
        title: "Unsupported schema union",
        messageFormat: "Schema union at '{0}' is not supported: {1}",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>The consumer cannot compile generated JSON union contracts.</summary>
    public static readonly DiagnosticDescriptor MissingJsonUnionSupport = new(
        id: "MOA026",
        title: "Schema unions require System.Text.Json 11",
        messageFormat: "This OpenAPI document uses schema unions, which require System.Text.Json 11 or later. Add a System.Text.Json 11 or later package reference to the consuming project on .NET 10, or target .NET 11 or later.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// A Native AOT or Request Delegate Generator build whose generated code other source generators cannot see.
    /// </summary>
    public static readonly DiagnosticDescriptor SinglePhaseGeneration = new(
        id: "MOA027",
        title: "Generated endpoints are not visible to other source generators",
        messageFormat: "MinimalOpenAPI generated this project's code in a single phase because {0}. EnableRequestDelegateGenerator is set to true, but the Request Delegate Generator and the System.Text.Json source generator cannot see the generated endpoints and contracts, so the generated endpoints are built with reflection at run time. They still run under JIT; this build does not support Native AOT or trimming for them.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>
    /// MOA027, as an error: the project publishes with Native AOT or trimming (<c>PublishAot</c> or
    /// <c>PublishTrimmed</c>), but the generated code is generated in a single phase, which that deployment cannot run.
    /// </summary>
    // MOA027 has one release-tracking entry (Warning); this descriptor raises it to an error for native publishing.
#pragma warning disable RS2001 // The same rule with a different severity, by design.
    public static readonly DiagnosticDescriptor SinglePhaseGenerationNativePublishing = new(
        id: "MOA027",
        title: "Generated endpoints are not visible to other source generators",
        messageFormat: "This project publishes with Native AOT or trimming (PublishAot or PublishTrimmed), but MinimalOpenAPI generated its code in a single phase because {0}. The Request Delegate Generator and the System.Text.Json source generator cannot see the generated endpoints and contracts, so they cannot run in that deployment. Build with a compiler that supports pre-compilation source output (Roslyn 5.9 or later, as in the .NET SDK 10.0.400 or later) and without setting MinimalOpenApiPreCompilation to false, or publish without PublishAot and PublishTrimmed.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);
#pragma warning restore RS2001

    /// <summary>
    /// MOA030: the project publishes with Native AOT or trimming, but sets <c>EnableRequestDelegateGenerator</c> to
    /// false, so its generated endpoints would be built with reflection at run time.
    /// </summary>
    public static readonly DiagnosticDescriptor NativePublishingWithoutRequestDelegateGenerator = new(
        id: "MOA030",
        title: "Native publishing with the Request Delegate Generator disabled",
        messageFormat: "This project publishes with Native AOT or trimming (PublishAot or PublishTrimmed), but EnableRequestDelegateGenerator is set to false, so the Request Delegate Generator does not build the endpoints generated from '{0}' and they would be built with reflection at run time, which that deployment does not support. Remove the EnableRequestDelegateGenerator setting (the SDK enables it for PublishAot and PublishTrimmed) or set it to true.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// MOA029, as an error: a multipart operation is bound by the framework's reflection-based complex form mapper,
    /// which Native AOT and trimming do not support, in a project published with either. JIT applications keep that
    /// binding unchanged.
    /// </summary>
    // MOA029 has one release-tracking entry (Warning, the JIT case below); native publishing raises it to an error.
#pragma warning disable RS2001 // The same rule with a different severity, by design.
    public static readonly DiagnosticDescriptor MultipartRuntimeBinding = new(
        id: "MOA029",
        title: "Multipart form bound with reflection at run time",
        messageFormat: "The multipart form of operation '{0}' is bound by the framework's complex form mapper, which Native AOT and trimming do not support and this project publishes with, because {1}. Bind the form field by field: map the component to a type MinimalOpenAPI can construct (an accessible constructor, and an assignable member of the same name and type for each property of the schema), or avoid arrays of objects, dictionaries and allOf in the form.",
        category: "MinimalOpenAPI",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);
#pragma warning restore RS2001

    /// <summary>
    /// MOA029, in a JIT build in which the Request Delegate Generator runs: a multipart operation is bound by the
    /// framework's complex form mapper and mapped where the validation generator does not see it, so
    /// <c>AddValidation()</c> does not validate it. The operation runs; this is a loss of validation, not of Native AOT
    /// compatibility. Without the Request Delegate Generator the operation is validated and nothing is reported.
    /// </summary>
    public static readonly DiagnosticDescriptor MultipartRuntimeBindingNotValidated = new(
        id: "MOA029",
        title: "Multipart form bound with reflection at run time is not validated",
        messageFormat: "The multipart form of operation '{0}' is bound by the framework's complex form mapper because {1}. The Request Delegate Generator runs in this project (PublishAot, EnableRequestDelegateGenerator or an endpoint-generating class library), which cannot build such an endpoint, so it is mapped where the validation generator does not see it either: AddValidation() does not validate this operation's values. The endpoint still runs under JIT; this warning is about the missing validation, not about Native AOT compatibility. Bind the form field by field: map the component to a type MinimalOpenAPI can construct (an accessible constructor, and an assignable member of the same name and type for each property of the schema), or avoid arrays of objects, dictionaries and allOf in the form.",
        category: "MinimalOpenAPI",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>
    /// MOA028: an application published with Native AOT or trimming references a library whose generated endpoints were
    /// compiled without the Request Delegate Generator.
    /// </summary>
    public static readonly DiagnosticDescriptor ReferencedEndpointsNotNativeAotCompatible = new(
        id: "MOA028",
        title: "Referenced generated endpoints do not support Native AOT",
        messageFormat: "The endpoints of OpenAPI document '{0}' in referenced assembly '{1}' do not support Native AOT or trimming, which this project publishes with: {2}. {3}.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    /// <summary>
    /// MOA031: on .NET 10, generated endpoints have validated request inputs but the project contains no
    /// <c>AddValidation()</c> call site, so ASP.NET Core does not validate them.
    /// </summary>
    public static readonly DiagnosticDescriptor ValidationNotRegistered = new(
        id: "MOA031",
        title: "Generated endpoints are not registered for validation",
        messageFormat: "The endpoints generated from '{0}' have request inputs with generated validation attributes, but no AddValidation() call was found in this project. On .NET 10, ASP.NET Core only validates the endpoints of the project whose code calls AddValidation(), and MinimalOpenAPI does not call it for you there, so these constraints are not enforced. Call builder.Services.AddValidation() in this project; in a class library, call it from an extension method that the host calls. On .NET 11 and later MinimalOpenAPI registers validation itself. Suppress this warning if the constraints are intentionally not enforced.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>
    /// MOA032: on .NET 10, the project has several <c>AddValidation()</c> call sites, which fails ASP.NET Core's
    /// validation generator (CS8785), so none of the project's endpoints are validated.
    /// </summary>
    public static readonly DiagnosticDescriptor MultipleValidationRegistrations = new(
        id: "MOA032",
        title: "Several AddValidation() call sites in one project",
        messageFormat: "This project calls AddValidation() at {0} call sites. On .NET 10, ASP.NET Core's validation generator fails for a project with more than one call site (warning CS8785), and then validates none of this project's endpoints, including the endpoints generated from '{1}'. Keep a single AddValidation() call site in this project.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);

    /// <summary>
    /// MOA033: the project calls <c>AddValidation()</c>, but single-phase generation hides the generated endpoints
    /// from ASP.NET Core's validation generator, so they are not validated.
    /// </summary>
    public static readonly DiagnosticDescriptor SinglePhaseValidationNotApplied = new(
        id: "MOA033",
        title: "Generated endpoints are not validated in single-phase generation",
        messageFormat: "This project calls AddValidation(), but MinimalOpenAPI generated its code in a single phase because {0}, so ASP.NET Core's validation generator cannot see the endpoints generated from '{1}' and does not validate their request inputs. Build with a compiler that supports pre-compilation source output (Roslyn 5.9 or later, as in the .NET SDK 10.0.400 or later) and without setting MinimalOpenApiPreCompilation to false. Registering validation again does not change this.",
        category: Category,
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true);
}