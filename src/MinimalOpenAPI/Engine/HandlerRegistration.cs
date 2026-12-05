using Microsoft.CodeAnalysis;

using MinimalOpenAPI.Generator.CodeGen;
using MinimalOpenAPI.Generator.Diagnostics;

using static MinimalOpenAPI.Generator.Engine.DocumentGenerationEngine;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>
/// The compilation-dependent part of generation for a document that generates <c>Endpoints</c>: matches the
/// handler and endpoint configuration implementations discovered in the consumer's code against the
/// document's operations, reports missing and duplicate implementations, and emits DI registration and the
/// document's entry point.
/// </summary>
internal static class HandlerRegistration
{
    internal static void Emit(GenerationOutput output, DocumentPlan plan, ClassInfo[] allClasses, bool isLibrary, GeneratedJsonContext? jsonContext = null, string? nativeAotLimitation = null)
    {
        var input = plan.Input;
        var operations = plan.Operations;
        var rootNamespace = input.RootNamespace;
        var specName = input.SpecName;
        var openApiFilePath = input.Path;
        var schemaId = input.SchemaId;
        var publishAs = input.PublishAs;
        var displayName = input.DisplayName;
        var displayVersion = input.DisplayVersion;

        // Discover handlers and configurations, emit diagnostics
        var handlers = new List<DiscoveredImplementation>();
        var configurations = new List<DiscoveredImplementation>();
        var unimplementedHandlers = new List<string>();

        foreach (var op in operations)
        {
            var handlerBase = TypeMapper.HandlerClassName(op.OperationId);
            var configurationBase = TypeMapper.EndpointConfigurationBaseClassName(op.OperationId);

            // Discover handler implementations
            var handlerImpls = allClasses
                .Where(c => c.BaseTypeNames.Contains(handlerBase))
                .ToList();

            switch (handlerImpls.Count)
            {
                case 0:
                    // Recorded on the assembly attribute: a project referencing this one may implement it,
                    // and the application reports MOA001 if none does. A library therefore stays silent.
                    unimplementedHandlers.Add(handlerBase);
                    if (!isLibrary)
                    {
                        output.ReportDiagnostic(Diagnostic.Create(
                            DiagnosticDescriptors.MissingHandlerImplementation,
                            CreateOpenApiLocation(openApiFilePath),
                            $"{rootNamespace}.{specName}.Endpoints.{handlerBase}",
                            ""));
                    }
                    break;
                case 1:
                    handlers.Add(new DiscoveredImplementation
                    {
                        BaseName = handlerBase,
                        FullName = handlerImpls[0].FullName
                    });
                    break;
                default:
                    output.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.DuplicateHandlerImplementation,
                        CreateOpenApiLocation(openApiFilePath),
                        handlerBase,
                        string.Join(", ", handlerImpls.Select(h => h.FullName))));
                    break;
            }

            // Discover configuration implementations
            var configurationImpls = allClasses
                .Where(c => c.BaseTypeNames.Contains(configurationBase))
                .ToList();

            switch (configurationImpls.Count)
            {
                case 0:
                    break; // Optional, none is fine
                case 1:
                    configurations.Add(new DiscoveredImplementation
                    {
                        BaseName = configurationBase,
                        FullName = configurationImpls[0].FullName
                    });
                    break;
                default:
                    output.ReportDiagnostic(Diagnostic.Create(
                        DiagnosticDescriptors.DuplicateEndpointConfigurationImplementation,
                        CreateOpenApiLocation(openApiFilePath),
                        configurationBase,
                        string.Join(", ", configurationImpls.Select(c => c.FullName))));
                    break;
            }
        }

        // Generate DI registration
        var diSource = DependencyInjectionRegistrationGenerator.Generate(
            operations,
            handlers,
            configurations,
            rootNamespace,
            specName,
            jsonContext?.TypeName);
        output.AddSource(InfrastructureHintName(specName, "DependencyInjection"), diSource, GeneratedSourceKind.Registration);
        output.AddSource(
            InfrastructureHintName(specName, "EntryPoint"),
            DependencyInjectionRegistrationGenerator.GenerateEntryPoint(
                rootNamespace,
                specName,
                schemaId,
                System.IO.Path.GetFileName(openApiFilePath),
                publishAs,
                displayName,
                displayVersion,
                unimplementedHandlers,
                configurations.Select(c => c.BaseName).ToList(),
                nativeAotLimitation,
                recordNativeAotCompatibility: isLibrary),
            GeneratedSourceKind.Registration);
    }
}