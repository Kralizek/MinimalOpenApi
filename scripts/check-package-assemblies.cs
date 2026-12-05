// Metadata-only checks of the packed MinimalOpenAPI package's assembly boundary (#128): the runtime assemblies under
// lib/ contain no compiler code and reference neither Roslyn nor the parsers, and keep their runtime API; the
// analyzer under analyzers/dotnet/cs is the netstandard2.0 source generator. Run by scripts/validate-package.sh:
//   dotnet run --file check-package-assemblies.cs -- <package.nupkg>
// Nothing is loaded or executed: the assemblies are read with System.Reflection.Metadata.
using System.IO.Compression;
using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
using System.Xml.Linq;

if (args.Length != 1)
{
    Console.Error.WriteLine("Usage: check-package-assemblies.cs <package.nupkg>");
    return 2;
}

var failures = new List<string>();
using var package = ZipFile.OpenRead(args[0]);

string[] runtimeEntries = ["lib/net10.0/MinimalOpenAPI.dll", "lib/net11.0/MinimalOpenAPI.dll"];
string[] forbiddenReferencePrefixes = ["Microsoft.CodeAnalysis", "MinimalOpenAPI.Abstractions", "MinimalOpenAPI.Parser.", "YamlDotNet"];
// The supported runtime and handler-facing API (namespace MinimalOpenAPI) that applications and generated code use.
string[] runtimeTypes =
[
    "ServiceCollectionExtensions",
    "IMinimalOpenApiFactory`2",
    "IHandlerArgument`1",
    "MinimalOpenApiDocumentAttribute",
    "OpenApiSchemaEndpoint",
    "OpenApiSchemaMapResult",
];
string[] runtimeMethods = ["AddMinimalOpenApi", "MapMinimalOpenApiEndpoints", "MapOpenApiSchemas"];

foreach (var entry in runtimeEntries)
{
    using var assembly = Open(entry);
    if (assembly is null)
        continue;
    var reader = assembly.GetMetadataReader();

    foreach (var handle in reader.AssemblyReferences)
    {
        var name = reader.GetString(reader.GetAssemblyReference(handle).Name);
        if (forbiddenReferencePrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal)))
            failures.Add($"{entry} references the compiler assembly '{name}'");
    }

    var publicTypes = new HashSet<string>(StringComparer.Ordinal);
    var compilerTypes = new List<string>();
    foreach (var handle in reader.TypeDefinitions)
    {
        var type = reader.GetTypeDefinition(handle);
        var ns = reader.GetString(type.Namespace);
        var name = reader.GetString(type.Name);
        if (ns.StartsWith("MinimalOpenAPI.Generator", StringComparison.Ordinal))
            compilerTypes.Add($"{ns}.{name}");
        if (type.GetCustomAttributes().Any(attribute => AttributeName(reader, reader.GetCustomAttribute(attribute)) == "Microsoft.CodeAnalysis.GeneratorAttribute"))
            failures.Add($"{entry} contains the source generator '{ns}.{name}'");
        if (ns == "MinimalOpenAPI" && (type.Attributes & System.Reflection.TypeAttributes.VisibilityMask) == System.Reflection.TypeAttributes.Public)
        {
            publicTypes.Add(name);
            if (name == "ServiceCollectionExtensions")
            {
                foreach (var method in type.GetMethods())
                    publicTypes.Add("ServiceCollectionExtensions." + reader.GetString(reader.GetMethodDefinition(method).Name));
            }
        }
    }

    if (compilerTypes.Count > 0)
        failures.Add($"{entry} contains {compilerTypes.Count} compiler type(s), such as '{compilerTypes[0]}'");
    foreach (var expected in runtimeTypes.Where(t => !publicTypes.Contains(t)))
        failures.Add($"{entry} is missing the public runtime type 'MinimalOpenAPI.{expected}'");
    foreach (var expected in runtimeMethods.Where(m => !publicTypes.Contains("ServiceCollectionExtensions." + m)))
        failures.Add($"{entry} is missing 'MinimalOpenAPI.ServiceCollectionExtensions.{expected}'");

    // IsAotCompatible marks the assembly trimmable.
    if (!AssemblyMetadata(reader).Contains(("IsTrimmable", "True")))
        failures.Add($"{entry} is not marked [AssemblyMetadata(\"IsTrimmable\", \"True\")] (IsAotCompatible)");
}

const string analyzerEntry = "analyzers/dotnet/cs/MinimalOpenAPI.dll";
using (var analyzer = Open(analyzerEntry))
{
    if (analyzer is not null)
    {
        var reader = analyzer.GetMetadataReader();
        var name = reader.GetString(reader.GetAssemblyDefinition().Name);
        if (name != "MinimalOpenAPI")
            failures.Add($"{analyzerEntry} is the assembly '{name}', not 'MinimalOpenAPI'");
        if (!reader.AssemblyReferences.Any(h => reader.GetString(reader.GetAssemblyReference(h).Name) == "Microsoft.CodeAnalysis"))
            failures.Add($"{analyzerEntry} does not reference Microsoft.CodeAnalysis");
        var generators = reader.TypeDefinitions
            .Select(reader.GetTypeDefinition)
            .Where(t => t.GetCustomAttributes().Any(a => AttributeName(reader, reader.GetCustomAttribute(a)) == "Microsoft.CodeAnalysis.GeneratorAttribute"))
            .Select(t => $"{reader.GetString(t.Namespace)}.{reader.GetString(t.Name)}")
            .ToList();
        if (!generators.SequenceEqual(["MinimalOpenAPI.Generator.MinimalOpenApiGenerator"]))
            failures.Add($"{analyzerEntry} declares the generators [{string.Join(", ", generators)}], expected [MinimalOpenAPI.Generator.MinimalOpenApiGenerator]");
        var framework = reader.GetAssemblyDefinition().GetCustomAttributes()
            .Select(reader.GetCustomAttribute)
            .Where(a => AttributeName(reader, a) == "System.Runtime.Versioning.TargetFrameworkAttribute")
            .Select(a => FirstStringArgument(reader, a))
            .FirstOrDefault();
        if (framework != ".NETStandard,Version=v2.0")
            failures.Add($"{analyzerEntry} targets '{framework}', not .NETStandard 2.0 (compiler hosts load it)");
    }
}

// The nuspec: no package dependency (the compiler assemblies are bundled), and the ASP.NET Core shared framework
// for each runtime target framework.
var nuspecEntry = package.Entries.Single(e => e.FullName.EndsWith(".nuspec", StringComparison.Ordinal) && !e.FullName.Contains('/'));
XDocument nuspec;
using (var stream = nuspecEntry.Open())
    nuspec = XDocument.Load(stream);
var dependencies = nuspec.Descendants().Where(e => e.Name.LocalName == "dependency").Select(e => (string?)e.Attribute("id")).ToList();
if (dependencies.Count > 0)
    failures.Add($"the nuspec declares package dependencies: {string.Join(", ", dependencies)}");
foreach (var framework in new[] { "net10.0", "net11.0" })
{
    var references = nuspec.Descendants()
        .Where(e => e.Name.LocalName == "group" && (string?)e.Attribute("targetFramework") == framework && e.Parent?.Name.LocalName == "frameworkReferences")
        .SelectMany(e => e.Elements().Select(r => (string?)r.Attribute("name")))
        .ToList();
    if (!references.SequenceEqual(["Microsoft.AspNetCore.App"]))
        failures.Add($"the nuspec's {framework} framework references are [{string.Join(", ", references)}], expected [Microsoft.AspNetCore.App]");
}

foreach (var failure in failures)
    Console.Error.WriteLine("FAIL " + failure);
if (failures.Count > 0)
    return 1;
Console.WriteLine($"Package assemblies checked: {string.Join(", ", runtimeEntries)} (runtime only), {analyzerEntry} (generator).");
return 0;

PEReader? Open(string entry)
{
    var zipEntry = package.GetEntry(entry);
    if (zipEntry is null)
    {
        failures.Add($"the package has no '{entry}'");
        return null;
    }

    var buffer = new MemoryStream();
    using (var stream = zipEntry.Open())
        stream.CopyTo(buffer);
    buffer.Position = 0;
    return new PEReader(buffer);
}

static string AttributeName(MetadataReader reader, CustomAttribute attribute)
{
    var constructor = attribute.Constructor;
    EntityHandle parent = constructor.Kind switch
    {
        HandleKind.MemberReference => reader.GetMemberReference((MemberReferenceHandle)constructor).Parent,
        HandleKind.MethodDefinition => reader.GetMethodDefinition((MethodDefinitionHandle)constructor).GetDeclaringType(),
        _ => default,
    };
    return parent.Kind switch
    {
        HandleKind.TypeReference => reader.GetTypeReference((TypeReferenceHandle)parent) is var r ? $"{reader.GetString(r.Namespace)}.{reader.GetString(r.Name)}" : "",
        HandleKind.TypeDefinition => reader.GetTypeDefinition((TypeDefinitionHandle)parent) is var d ? $"{reader.GetString(d.Namespace)}.{reader.GetString(d.Name)}" : "",
        _ => "",
    };
}

static string? FirstStringArgument(MetadataReader reader, CustomAttribute attribute)
{
    var blob = reader.GetBlobReader(attribute.Value);
    return blob.ReadUInt16() == 1 ? blob.ReadSerializedString() : null;
}

static HashSet<(string, string?)> AssemblyMetadata(MetadataReader reader)
{
    var values = new HashSet<(string, string?)>();
    foreach (var handle in reader.GetAssemblyDefinition().GetCustomAttributes())
    {
        var attribute = reader.GetCustomAttribute(handle);
        if (AttributeName(reader, attribute) != "System.Reflection.AssemblyMetadataAttribute")
            continue;
        var blob = reader.GetBlobReader(attribute.Value);
        if (blob.ReadUInt16() != 1)
            continue;
        values.Add((blob.ReadSerializedString() ?? string.Empty, blob.ReadSerializedString()));
    }
    return values;
}
