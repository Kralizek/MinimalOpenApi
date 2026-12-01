using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.AspNetCore.Mvc;

namespace AotProbe;

/// <summary>
/// The hand-maintained list of JSON types that Native AOT requires today (issue #128, blocker 2): every
/// request and response body of the probe documents. It can only list types generated in another assembly:
/// the inline response bodies that are generated with the endpoints in this project
/// (GetItemEndpointBase.NotFoundResponse, ConfiguredEndpointBase.OkResponse, the catalog's inline types) cannot be listed (SYSLIB1030),
/// except in MinimalOpenAPI.Aot.Precompiled, which compiles the generated files as ordinary source.
/// </summary>
[JsonSerializable(typeof(Json.Contracts.Pong))]
[JsonSerializable(typeof(Json.Contracts.ItemRequest))]
[JsonSerializable(typeof(Json.Contracts.ItemResponse))]
[JsonSerializable(typeof(Parameters.Contracts.ParameterEcho))]
[JsonSerializable(typeof(Multipart.Contracts.UploadSummary))]
[JsonSerializable(typeof(Unions.Contracts.Shape))]
[JsonSerializable(typeof(Unions.Contracts.Scalar))]
[JsonSerializable(typeof(Validation.Contracts.Profile))]
[JsonSerializable(typeof(AppInfo))]
[JsonSerializable(typeof(AppValidated))]
[JsonSerializable(typeof(ProblemDetails))]
[JsonSerializable(typeof(HttpValidationProblemDetails))]
[JsonSerializable(typeof(string))]
#if PRECOMPILED
[JsonSerializable(typeof(Json.Endpoints.GetItemEndpointBase.NotFoundResponse), TypeInfoPropertyName = "GetItemNotFoundResponse")]
// Inline types of different operations share names (OkResponse, Request): SYSLIB1031 without TypeInfoPropertyName.
[JsonSerializable(typeof(Configuration.Endpoints.ConfiguredEndpointBase.OkResponse), TypeInfoPropertyName = "ConfiguredOkResponse")]
[JsonSerializable(typeof(Catalog.Endpoints.CreateCatalogEntryEndpointBase.Request), TypeInfoPropertyName = "CreateCatalogEntryRequest")]
[JsonSerializable(typeof(Catalog.Endpoints.CreateCatalogEntryEndpointBase.OkResponse), TypeInfoPropertyName = "CreateCatalogEntryOkResponse")]
[JsonSerializable(typeof(Catalog.Endpoints.CreateCatalogEntryEndpointBase.ConflictResponse), TypeInfoPropertyName = "CreateCatalogEntryConflictResponse")]
#endif
[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
internal sealed partial class ProbeJsonContext : JsonSerializerContext;