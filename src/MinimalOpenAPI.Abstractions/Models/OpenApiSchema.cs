namespace MinimalOpenAPI.Abstractions.Models;

/// <summary>Describes the shape of a value in an OpenAPI document, mapping to a JSON Schema subset.</summary>
public sealed class OpenApiSchema
{
    /// <summary>The JSON Schema primitive type (e.g. <c>string</c>, <c>integer</c>, <c>array</c>, <c>object</c>).</summary>
    public string? Type { get; init; }

    /// <summary>An optional format hint that refines the primitive type (e.g. <c>uuid</c>, <c>date-time</c>, <c>int64</c>).</summary>
    public string? Format { get; init; }

    /// <summary>Whether the value is allowed to be <see langword="null"/>.</summary>
    public bool Nullable { get; init; }

    /// <summary>
    /// Indicates the property is only present in responses (<c>readOnly: true</c>).
    /// </summary>
    public bool ReadOnly { get; init; }

    /// <summary>
    /// Indicates the property is only present in requests (<c>writeOnly: true</c>).
    /// </summary>
    public bool WriteOnly { get; init; }

    /// <summary>
    /// The name of a component schema referenced via <c>$ref</c> (e.g. <c>TodoItem</c>).
    /// A normalized nullable reference can also carry nullability and annotations from its wrapper.
    /// </summary>
    public string? Reference { get; init; }

    /// <summary>
    /// The original <c>$ref</c> text as authored in the OpenAPI document.
    /// Parsers retain this value so validation can distinguish a normalized local
    /// <c>#/components/schemas/...</c> reference from an external or relative reference
    /// that happens to have the same text as a local component name.
    /// </summary>
    public string? RawReference { get; init; }

    /// <summary>For <c>array</c>-typed schemas, describes the element type.</summary>
    public OpenApiSchema? Items { get; init; }

    /// <summary>
    /// OpenAPI <c>allOf</c> composition list. When non-empty, object properties from all entries
    /// are flattened into an effective generated DTO shape.
    /// </summary>
    public List<OpenApiSchema> AllOf { get; init; } = new List<OpenApiSchema>();

    /// <summary>The ordered alternatives from the OpenAPI <c>oneOf</c> composition, or <see langword="null"/> when absent.</summary>
    public List<OpenApiSchema>? OneOf { get; init; }

    /// <summary>The ordered alternatives from the OpenAPI <c>anyOf</c> composition, or <see langword="null"/> when absent.</summary>
    public List<OpenApiSchema>? AnyOf { get; init; }

    /// <summary>Discriminator metadata authored on this schema, when present.</summary>
    public OpenApiDiscriminator? Discriminator { get; init; }

    /// <summary>Named properties of an <c>object</c>-typed schema, keyed by property name.</summary>
    public Dictionary<string, OpenApiSchema> Properties { get; init; } = new Dictionary<string, OpenApiSchema>(StringComparer.Ordinal);

    /// <summary>The set of property names that are required on this schema.</summary>
    public List<string> Required { get; init; } = new List<string>();

    /// <summary>
    /// The set of allowed values for this schema (OpenAPI <c>enum</c> keyword).
    /// When non-<see langword="null"/>, the schema represents an enumeration.
    /// </summary>
    public List<string>? Enum { get; init; }

    /// <summary>Minimum allowed length for a <c>string</c>-typed schema (<c>minLength</c> keyword).</summary>
    public int? MinLength { get; init; }

    /// <summary>Maximum allowed length for a <c>string</c>-typed schema (<c>maxLength</c> keyword).</summary>
    public int? MaxLength { get; init; }

    /// <summary>Regular-expression pattern for a <c>string</c>-typed schema (<c>pattern</c> keyword).</summary>
    public string? Pattern { get; init; }

    /// <summary>Inclusive lower bound for an <c>integer</c> or <c>number</c>-typed schema (<c>minimum</c> keyword).</summary>
    public double? Minimum { get; init; }

    /// <summary>The authored numeric text of <c>minimum</c>, retained for exact integral validation.</summary>
    public string? MinimumLiteral { get; init; }

    /// <summary>Inclusive upper bound for an <c>integer</c> or <c>number</c>-typed schema (<c>maximum</c> keyword).</summary>
    public double? Maximum { get; init; }

    /// <summary>The authored numeric text of <c>maximum</c>, retained for exact integral validation.</summary>
    public string? MaximumLiteral { get; init; }

    /// <summary>Minimum number of items for an <c>array</c>-typed schema (<c>minItems</c> keyword).</summary>
    public int? MinItems { get; init; }

    /// <summary>Maximum number of items for an <c>array</c>-typed schema (<c>maxItems</c> keyword).</summary>
    public int? MaxItems { get; init; }

    /// <summary>
    /// Schema for the values of a free-form map (<c>additionalProperties</c> keyword, object form).
    /// When non-<see langword="null"/> and <see cref="Properties"/> is empty, the schema
    /// represents a <c>Dictionary&lt;string, T&gt;</c> where <c>T</c> is mapped from this schema.
    /// </summary>
    public OpenApiSchema? AdditionalProperties { get; init; }

    /// <summary>
    /// Whether the schema permits any additional properties (boolean <c>additionalProperties: true</c>).
    /// When <see langword="true"/> and <see cref="Properties"/> is non-empty, generated records include
    /// a <c>[JsonExtensionData] Dictionary&lt;string, JsonElement&gt;?</c> property to capture
    /// extra key-value pairs at runtime.
    /// When <see langword="true"/> and <see cref="Properties"/> is empty, the schema maps to
    /// <c>Dictionary&lt;string, object&gt;</c> at the use site (no record is generated for the
    /// component).
    /// </summary>
    public bool AdditionalPropertiesAllowed { get; init; }

    /// <summary>
    /// The default value for this schema (<c>default</c> keyword), stored as its raw string
    /// representation regardless of the underlying JSON type.
    /// Used to emit property initializers on generated <c>Parameters</c> record properties.
    /// </summary>
    public string? Default { get; init; }

    /// <summary>The authored type of a scalar default, when available from the parser.</summary>
    public SchemaDefaultKind? DefaultKind { get; init; }

    /// <summary>Whether an explicit default is null or a non-scalar value.</summary>
    public bool HasNonScalarDefault { get; init; }

    /// <summary>
    /// The scalar value of the JSON Schema <c>const</c> keyword (OpenAPI 3.1 and later), stored as its raw string
    /// representation; <see langword="null"/> when absent, <see langword="null"/>, or not a scalar.
    /// </summary>
    public string? Const { get; init; }

    /// <summary>The authored type of <see cref="Const"/>, when available from the parser.</summary>
    public SchemaDefaultKind? ConstKind { get; init; }
}

/// <summary>The authored type of an OpenAPI scalar <c>default</c> or <c>const</c> value.</summary>
public enum SchemaDefaultKind
{
    /// <summary>A string scalar.</summary>
    String,
    /// <summary>A numeric scalar.</summary>
    Number,
    /// <summary>A Boolean scalar.</summary>
    Boolean
}