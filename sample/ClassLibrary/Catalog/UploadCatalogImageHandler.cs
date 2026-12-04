using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Contracts.Catalog.Contracts;
using Contracts.Catalog.Endpoints;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Contracts.Handlers;

/// <summary>Handles the multipart <c>POST /catalog/items/{id}/images</c>, declared and handled in a class library.</summary>
public sealed class UploadCatalogImageHandler : UploadCatalogImageEndpointBase
{
    public override Task<Ok<CatalogImage>> HandleAsync(int id, Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new CatalogImage
        {
            ItemId = id,
            FileName = request.Image.FileName,
            Kind = request.Kind,
            Caption = request.Caption,
            Tags = request.Tags?.ToArray() ?? [],
            CropWidth = request.Crop?.Width,
        }));
}

/// <summary>The sample has no antiforgery tokens; a browser-facing application would keep the protection.</summary>
public sealed class UploadCatalogImageEndpointConfiguration : UploadCatalogImageEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}