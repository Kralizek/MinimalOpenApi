using MinimalOpenAPI;
using MinimalOpenAPI.Samples.UnionsAndEnums;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IPetRepository, InMemoryPetRepository>();
builder.Services.AddMinimalOpenApi();
// Enforce the contract's constraints (minLength, maximum, ...) before the handlers run. Needed on .NET 10;
// on .NET 11 AddMinimalOpenApi() registers validation itself and this call is harmless.
builder.Services.AddValidation();

var app = builder.Build();

app.MapMinimalOpenApiEndpoints();
app.MapOpenApiSchemas();

app.Run();