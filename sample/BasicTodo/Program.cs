using MinimalOpenAPI;
using MinimalOpenAPI.Samples.BasicTodo;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton<InMemoryTodoStore>();
builder.Services.AddMinimalOpenApi();
// Enforce the contract's constraints (minLength, maximum, ...) before the handlers run. Needed on .NET 10;
// on .NET 11 AddMinimalOpenApi() registers validation itself and this call is harmless.
builder.Services.AddValidation();

var app = builder.Build();

app.MapMinimalOpenApiEndpoints();

app.Run();

// Expose Program for WebApplicationFactory in integration tests
public partial class Program { }