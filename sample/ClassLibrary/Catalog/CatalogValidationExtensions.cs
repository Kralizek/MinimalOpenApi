using Microsoft.Extensions.DependencyInjection;

namespace Contracts;

/// <summary>Validation registration for the endpoints this library maps.</summary>
public static class CatalogValidationExtensions
{
    /// <summary>
    /// Registers ASP.NET Core validation for the endpoints mapped in this library. The framework's
    /// validation source generator only describes endpoints of the project that calls
    /// <c>AddValidation()</c>, so a host's own call does not cover them; the host calls this method
    /// as well (see "Register validation across assemblies" in the ASP.NET Core validation docs).
    /// Keep exactly one <c>AddValidation()</c> call per project: on .NET 10 a second call site in
    /// the same project disables the generated validation.
    /// </summary>
    public static IServiceCollection AddCatalogValidation(this IServiceCollection services)
        => services.AddValidation();
}