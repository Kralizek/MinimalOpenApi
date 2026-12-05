using Microsoft.AspNetCore.Antiforgery;
using System.Text.Json.Serialization.Metadata;

using MinimalOpenAPI;
using MinimalOpenAPI.Samples.SmokeTest;
using MinimalOpenAPI.Samples.SmokeTest.Certification.Contracts;

#if TRIMMED_STARTUP_WORKAROUND
TrimmedStartupWorkaround.Apply();
#endif
var builder = WebApplication.CreateSlimBuilder(args);
// Additive JSON configuration before AddMinimalOpenApi(): the application's context first in the chain
// and a converter for a mapped CLR type.
builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.TypeInfoResolverChain.Insert(0, ApplicationJsonContext.Default);
    options.SerializerOptions.Converters.Add(new CelsiusJsonConverter());
});
builder.Services.AddMinimalOpenApi();
// ...and after it: a resolver modifier applied to generated payloads.
builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.TypeInfoResolver = options.SerializerOptions.TypeInfoResolver!.WithAddedModifier(typeInfo =>
    {
        if (typeInfo.Type == typeof(Reading) && typeInfo.Properties.FirstOrDefault(p => p.Name == "internalNote") is { } note)
            typeInfo.Properties.Remove(note);
    }));
builder.Services.AddAntiforgery();
if (builder.Configuration["validation"] == "true")
    builder.Services.AddValidation();

var app = builder.Build();
app.UseAntiforgery();
// An application route-group filter around every generated endpoint.
app.MapMinimalOpenApiEndpoints().AddEndpointFilter(async (context, next) =>
{
    context.HttpContext.Response.Headers["X-Group-Filter"] = "on";
    return await next(context);
});
app.MapOpenApiSchemas();
// A handwritten endpoint next to the generated ones, serialized through the application's JSON context.
app.MapGet("/cert/antiforgery", (IAntiforgery antiforgery, HttpContext context)
    => TypedResults.Ok(new AntiforgeryToken(antiforgery.GetAndStoreTokens(context).RequestToken!)));
app.Run();
