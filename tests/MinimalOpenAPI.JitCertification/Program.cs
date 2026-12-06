using System.Text.Json.Serialization.Metadata;

using Microsoft.AspNetCore.Antiforgery;

using MinimalOpenAPI;
using MinimalOpenAPI.Samples.SmokeTest;
using MinimalOpenAPI.Samples.SmokeTest.Certification.Contracts;

var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, ApplicationJsonContext.Default);
    options.SerializerOptions.Converters.Add(new CelsiusJsonConverter());
});
builder.Services.AddMinimalOpenApi();
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolver = options.SerializerOptions.TypeInfoResolver!.WithAddedModifier(typeInfo =>
    {
        if (typeInfo.Type == typeof(Reading) && typeInfo.Properties.FirstOrDefault(p => p.Name == "internalNote") is { } note)
            typeInfo.Properties.Remove(note);
    }));
builder.Services.AddAntiforgery();
if (builder.Configuration.GetValue<bool>("validation"))
    builder.Services.AddValidation();

var app = builder.Build();
app.UseAntiforgery();
app.MapMinimalOpenApiEndpoints().AddEndpointFilter(async (context, next) =>
{
    context.HttpContext.Response.Headers["X-Group-Filter"] = "on";
    return await next(context);
});
var schemas = app.MapOpenApiSchemas();
foreach (var schema in schemas.Schemas)
{
    schema.Endpoint.AddEndpointFilter(async (context, next) =>
    {
        var result = await next(context);
        return context.HttpContext.Request.Headers["x-replace-schema"] == "true"
            ? Results.Text(result is IFileHttpResult ? "replaced schema file" : "unexpected schema result", "text/plain", statusCode: 203)
            : result;
    });
}

app.MapGet("/cert/antiforgery", (IAntiforgery antiforgery, HttpContext context)
    => TypedResults.Ok(new AntiforgeryToken(antiforgery.GetAndStoreTokens(context).RequestToken!)));
app.Run();
