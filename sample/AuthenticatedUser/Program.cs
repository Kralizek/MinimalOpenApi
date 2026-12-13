using Microsoft.AspNetCore.Authentication;

namespace MinimalOpenAPI.Samples.AuthenticatedUser;

/// <summary>
/// Entry point for the AuthenticatedUser sample. Declared as a named class so integration tests can reference it.
/// </summary>
public partial class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebApplication.CreateBuilder(args);

        // Authentication and authorization are ordinary ASP.NET Core middleware: MinimalOpenAPI does not enforce
        // the document's security requirements. The demo scheme trusts a header; use JWT bearer, cookies or OIDC.
        builder.Services
            .AddAuthentication(DemoAuthenticationHandler.SchemeName)
            .AddScheme<AuthenticationSchemeOptions, DemoAuthenticationHandler>(DemoAuthenticationHandler.SchemeName, configureOptions: null);
        builder.Services.AddAuthorization();

        // Handlers are scoped services resolved per request, so they receive these through their constructors.
        builder.Services.AddHttpContextAccessor();
        builder.Services.AddScoped<ICurrentUser, HttpContextCurrentUser>();
        builder.Services.AddSingleton<NoteStore>();

        builder.Services.AddMinimalOpenApi();
        // Enforce the contract's constraints (minLength, maximum, ...) before the handlers run. Needed on .NET 10;
        // on .NET 11 AddMinimalOpenApi() registers validation itself and this call is harmless.
        builder.Services.AddValidation();

        var app = builder.Build();

        app.UseAuthentication();
        app.UseAuthorization();

        // Every operation of this document requires an authenticated caller.
        app.MapMinimalOpenApiEndpoints().RequireAuthorization();

        await app.RunAsync();
    }
}