using MinimalOpenAPI;

var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.AddMinimalOpenApi();
if (builder.Configuration["validation"] == "true")
    builder.Services.AddValidation();

var app = builder.Build();
app.MapMinimalOpenApiEndpoints();
var schemas = app.MapOpenApiSchemas();
// A result-producing schema endpoint: a filter awaiting next observes the file result and, when asked by the
// request, replaces it. The Request Delegate Generator intercepted this mapping when the runtime assembly compiled.
foreach (var schema in schemas.Schemas)
{
    schema.Endpoint.AddEndpointFilter(async (context, next) =>
    {
        var result = await next(context);
        return context.HttpContext.Request.Headers["x-replace-schema"] == "true"
            ? Results.Text($"replaced {result?.GetType().Name}", "text/plain", statusCode: 203)
            : result;
    });
}
app.Run();