using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc;

namespace AotProbe;

/// <summary>
/// The hand-maintained list of JSON types that Native AOT requires today (issue #128, blocker 2): every
/// request and response body of the probe documents. It can only list types generated in another assembly:
/// the inline response bodies that are generated with the endpoints in this project
/// (GetItemEndpointBase.NotFoundResponse, ConfiguredEndpointBase.OkResponse) cannot be listed (SYSLIB1030),
/// except in MinimalOpenAPI.Aot.Precompiled, which compiles the generated files as ordinary source.
/// </summary>
[JsonSerializable(typeof(Json.Contracts.Pong))]
[JsonSerializable(typeof(Json.Contracts.ItemRequest))]
[JsonSerializable(typeof(Json.Contracts.ItemResponse))]
[JsonSerializable(typeof(Parameters.Contracts.ParameterEcho))]
[JsonSerializable(typeof(Multipart.Contracts.UploadSummary))]
[JsonSerializable(typeof(Unions.Contracts.Shape))]
[JsonSerializable(typeof(Unions.Contracts.Scalar))]
[JsonSerializable(typeof(ProblemDetails))]
[JsonSerializable(typeof(HttpValidationProblemDetails))]
[JsonSerializable(typeof(string))]
#if PRECOMPILED
[JsonSerializable(typeof(Json.Endpoints.GetItemEndpointBase.NotFoundResponse))]
[JsonSerializable(typeof(Configuration.Endpoints.ConfiguredEndpointBase.OkResponse))]
#endif
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal sealed partial class ProbeJsonContext : JsonSerializerContext;