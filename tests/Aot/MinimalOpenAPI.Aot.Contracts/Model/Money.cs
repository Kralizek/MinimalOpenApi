using System.Text.Json.Serialization;

namespace AotProbe.Model;

/// <summary>
/// A consumer-owned type that the <c>Money</c> component of json.yaml is mapped to with
/// <c>&lt;MinimalOpenApiType&gt;</c> (see ProbeDocuments.targets).
/// </summary>
public readonly record struct Money(
    [property: JsonPropertyName("amount")] double Amount,
    [property: JsonPropertyName("currency")] string Currency);