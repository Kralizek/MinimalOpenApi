using AotProbe.Multipart.Contracts;
using AotProbe.Multipart.Endpoints;

using Microsoft.AspNetCore.Mvc;

using MinimalOpenAPI.Enums;

namespace AotProbe;

/// <summary>
/// Experiment 5 (#128): the shape MinimalOpenAPI could generate for a multipart operation instead of one
/// complex <c>[FromForm]</c> record, which the Request Delegate Generator cannot bind (RDG003). Every form
/// field is bound as its own parameter by the framework, the existing public <c>Request</c> model is rebuilt,
/// and the handler is invoked unchanged. Kept from the generated endpoint: the required-fields filter (it
/// must run after binding, so required fields bind as nullable), the operation's endpoint configuration
/// (antiforgery policy) and the 200 metadata. It is mapped at <c>/uploads-params</c> next to the generated
/// <c>/uploads</c>, and the same checks run against both.
/// </summary>
public static class MultipartParameterMapping
{
    public const string Path = "/uploads-params";

    public static void Map(IEndpointRouteBuilder app)
    {
#if PRECOMPILED
        // The generated types are visible: the Request Delegate Generator intercepts the call.
        var endpoint = app.MapPost(Path, Handle);
#else
        // The generated types are not visible to the Request Delegate Generator, which would emit uncompilable
        // code for a handler that names them (CS0246 under PublishAot). A Delegate variable is not intercepted,
        // so the endpoint stays on the RequestDelegateFactory, like every generated endpoint of these layouts.
        Delegate handle = Handle;
        var endpoint = app.MapPost(Path, handle);
#endif

        endpoint
            .WithName("uploadParams")
            .Produces<UploadSummary>(StatusCodes.Status200OK)
            .AddEndpointFilter(static async (context, next) =>
            {
                // The generated required-fields filter, unchanged.
                if (!context.HttpContext.Request.HasFormContentType)
                {
                    return await next(context);
                }

                var form = await context.HttpContext.Request.ReadFormAsync(context.HttpContext.RequestAborted);
                var errors = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase);
                if (form.Files.GetFile("file") is null)
                {
                    errors["file"] = ["The file field is required."];
                }

                if (!form.ContainsKey("category"))
                {
                    errors["category"] = ["The category field is required."];
                }

                if (!form.ContainsKey("count"))
                {
                    errors["count"] = ["The count field is required."];
                }

                return errors.Count > 0 ? TypedResults.ValidationProblem(errors) : await next(context);
            });

        app.ServiceProvider.GetService<UploadEndpointConfigurationBase>()?.Configure(endpoint);
    }

    /// <summary>Every form field bound by the framework; the generated <c>Request</c> rebuilt for the handler.</summary>
    private static Task<Microsoft.AspNetCore.Http.HttpResults.Ok<UploadSummary>> Handle(
        [FromForm(Name = "file")] IFormFile? file,
        IFormFileCollection files,
        [FromForm(Name = "category")] EnumParameter<Category, MinimalOpenApiEnumCodecs.CategoryCodec>? category,
        [FromForm(Name = "count")] int? count,
        // Arrays through IFormCollection: ASP.NET Core 10's RequestDelegateFactory fails on [FromForm] string[] (500)
        // and the Request Delegate Generator cannot bind StringValues? from a form (RDG003).
        IFormCollection form,
        [FromForm(Name = "description")] string? description,
        [FromForm(Name = "metadata.title")] string? metadataTitle,
        [FromForm(Name = "metadata.rank")] int? metadataRank,
        UploadEndpointBase handler,
        CancellationToken cancellationToken)
    {
        // The required-fields filter has run: required members are present.
        var attachments = files.GetFiles("attachments");
        var request = new UploadEndpointBase.Request
        {
            File = file!,
            Attachments = attachments.Count > 0 ? attachments : null,
            Category = category!.Value.Value,
            Count = count!.Value,
            Labels = form["labels"] is { Count: > 0 } values ? [.. values.Select(static label => label ?? string.Empty)] : null,
            Description = description,
            Metadata = metadataTitle is null && metadataRank is null
                ? null
                : new UploadEndpointBase.RequestMetadata { Title = metadataTitle, Rank = metadataRank },
        };
        return handler.HandleAsync(request, cancellationToken);
    }
}