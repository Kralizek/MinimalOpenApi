using MinimalOpenAPI;

var builder = WebApplication.CreateSlimBuilder(args);
builder.Services.AddMinimalOpenApi();
if (builder.Configuration["validation"] == "true")
    builder.Services.AddValidation();

var app = builder.Build();
app.MapMinimalOpenApiEndpoints();
app.MapOpenApiSchemas();
app.Run();