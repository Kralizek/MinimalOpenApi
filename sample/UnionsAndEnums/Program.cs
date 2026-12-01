using MinimalOpenAPI;
using MinimalOpenAPI.Samples.UnionsAndEnums;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<IPetRepository, InMemoryPetRepository>();
builder.Services.AddMinimalOpenApi();

var app = builder.Build();

app.MapMinimalOpenApiEndpoints();
app.MapOpenApiSchemas();

app.Run();