using MinimalOpenAPI.Samples.TypeReuse.Domain;

namespace MinimalOpenAPI.Samples.TypeReuse;

/// <summary>
/// Entry point for the TypeReuse sample. Declared as a named class so integration tests can reference it.
/// </summary>
public partial class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // A converter can be registered for the whole application instead of with an attribute on the
        // type, for example for a type from an assembly you do not own.
        builder.Services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.Converters.Add(new PostalAddressJsonConverter()));

        builder.Services.AddSingleton<CharacterStore>();
        builder.Services.AddMinimalOpenApi();

        var app = builder.Build();

        app.MapMinimalOpenApiEndpoints();
        app.MapOpenApiSchemas();

        await app.RunAsync();
    }
}