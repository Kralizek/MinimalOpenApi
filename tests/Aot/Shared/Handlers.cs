using System.Collections.Concurrent;
using System.Text;

using AotProbe.Configuration.Endpoints;
using AotProbe.Files.Endpoints;
using AotProbe.Json.Contracts;
using AotProbe.Json.Endpoints;
using AotProbe.Multipart.Contracts;
using AotProbe.Multipart.Endpoints;
using AotProbe.Parameters.Contracts;
using AotProbe.Parameters.Endpoints;
using AotProbe.Unions.Contracts;
using AotProbe.Unions.Endpoints;

using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace AotProbe;

// One handler per operation of the probe documents. They are deliberately trivial: the probe tests
// binding, serialization and result execution, not business logic.

public sealed class PingHandler : PingEndpointBase
{
    public override Task<Ok<Pong>> HandleAsync(CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new Pong { Message = "pong" }));
}

internal static class ItemStore
{
    public static readonly ConcurrentDictionary<Guid, ItemResponse> Items = new();
}

public sealed class CreateItemHandler : CreateItemEndpointBase
{
    public override Task<Results<Created<ItemResponse>, BadRequestProblem>> HandleAsync(ItemRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            return Task.FromResult<Results<Created<ItemResponse>, BadRequestProblem>>(
                new BadRequestProblem(new ProblemDetails { Title = "Invalid item", Detail = "The name must not be empty." }));
        }

        var item = new ItemResponse
        {
            Id = Guid.NewGuid(),
            CreatedAt = DateTimeOffset.UnixEpoch,
            Name = request.Name,
            State = request.State,
            Attributes = request.Attributes,
            Tags = request.Tags,
            Price = request.Price,
        };
        ItemStore.Items[item.Id] = item;
        return Task.FromResult<Results<Created<ItemResponse>, BadRequestProblem>>(TypedResults.Created($"/items/{item.Id}", item));
    }
}

public sealed class GetItemHandler : GetItemEndpointBase
{
    public override Task<Results<Ok<ItemResponse>, NotFoundProblem>> HandleAsync(Guid id, CancellationToken cancellationToken)
        => Task.FromResult<Results<Ok<ItemResponse>, NotFoundProblem>>(
            ItemStore.Items.TryGetValue(id, out var item)
                ? TypedResults.Ok(item)
                : new NotFoundProblem(new NotFoundResponse { ItemId = id }));
}

public sealed class DeleteItemHandler : DeleteItemEndpointBase
{
    public override Task<NoContent> HandleAsync(Guid id, CancellationToken cancellationToken)
    {
        ItemStore.Items.TryRemove(id, out _);
        return Task.FromResult(TypedResults.NoContent());
    }
}

public sealed class EchoParametersHandler : EchoParametersEndpointBase
{
    public override Task<Ok<ParameterEcho>> HandleAsync(int id, Parameters parameters, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new ParameterEcho
        {
            Id = id,
            Limit = parameters.Limit ?? -1,
            State = parameters.State,
            Trace = parameters.XTrace,
            Session = parameters.Session,
        }));
}

public sealed class GetFileHandler : GetFileEndpointBase
{
    public override Task<Results<OkFile, GetFileEndpointBase.NotFoundProblem>> HandleAsync(string name, CancellationToken cancellationToken)
        => Task.FromResult<Results<OkFile, GetFileEndpointBase.NotFoundProblem>>(
            name == "hello.txt"
                ? new OkFile(Encoding.UTF8.GetBytes("hello"), "application/octet-stream")
                : new GetFileEndpointBase.NotFoundProblem(new ProblemDetails { Title = "File not found" }));
}

public sealed class UploadHandler : UploadEndpointBase
{
    public override Task<Ok<UploadSummary>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new UploadSummary
        {
            FileName = request.File.FileName,
            Length = request.File.Length,
            AttachmentCount = request.Attachments?.Count ?? 0,
            Category = request.Category,
            Count = request.Count,
            Labels = request.Labels,
            Description = request.Description,
            Title = request.Metadata?.Title,
            Rank = request.Metadata?.Rank,
        }));
}

public sealed class UploadEndpointConfiguration : UploadEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint) => endpoint.DisableAntiforgery();
}

public sealed class EchoShapeHandler : EchoShapeEndpointBase
{
    public override Task<Results<Ok<Shape>, NoContent>> HandleAsync(Shape request, CancellationToken cancellationToken)
        => Task.FromResult<Results<Ok<Shape>, NoContent>>(
            request.Value is Circle { Radius: 0 } ? TypedResults.NoContent() : TypedResults.Ok(request));
}

public sealed class EchoScalarHandler : EchoScalarEndpointBase
{
    public override Task<Ok<Scalar>> HandleAsync(Scalar request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}

public sealed class ConfiguredHandler : ConfiguredEndpointBase
{
    public override Task<Ok<OkResponse>> HandleAsync(CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(new OkResponse { Message = "configured" }));
}

/// <summary>Endpoint configuration base: adds an endpoint filter, the most common customization.</summary>
public sealed class ConfiguredEndpointConfiguration : ConfiguredEndpointConfigurationBase
{
    public override void Configure(RouteHandlerBuilder endpoint)
        => endpoint.AddEndpointFilter(static async (context, next) =>
        {
            context.HttpContext.Response.Headers["X-Configured"] = "yes";
            return await next(context);
        });
}
public sealed class CreateCatalogEntryHandler : AotProbe.Catalog.Endpoints.CreateCatalogEntryEndpointBase
{
    public override Task<Results<Ok<OkResponse>, ConflictProblem>> HandleAsync(Request request, CancellationToken cancellationToken)
        => Task.FromResult<Results<Ok<OkResponse>, ConflictProblem>>(
            request.Sku == "taken"
                ? new ConflictProblem(new ConflictResponse { Sku = request.Sku, Reason = "The SKU exists." })
                : TypedResults.Ok(new OkResponse
                {
                    Sku = request.Sku,
                    VariantCount = request.Variants.Length,
                    Summary = new OkResponseSummary { Colors = [.. request.Variants.Select(static v => v.Color)] },
                }));
}

public sealed class ValidateHandler : AotProbe.Validation.Endpoints.ValidateEndpointBase
{
    public override Task<Ok<AotProbe.Validation.Contracts.Profile>> HandleAsync(
        string code, Parameters parameters, AotProbe.Validation.Contracts.Profile request, CancellationToken cancellationToken)
        => Task.FromResult(TypedResults.Ok(request));
}