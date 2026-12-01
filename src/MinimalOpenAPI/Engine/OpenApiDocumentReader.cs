using System.Collections.Immutable;
using System.Text.RegularExpressions;

using MinimalOpenAPI.Abstractions;
using MinimalOpenAPI.Abstractions.Models;
using MinimalOpenAPI.Generator.CodeGen;
using MinimalOpenAPI.Parser.Json;
using MinimalOpenAPI.Parser.Yaml;

namespace MinimalOpenAPI.Generator.Engine;

/// <summary>
/// Reads OpenAPI documents: parser selection, parsing, spec names and content hashes. Depends only on the
/// document text and its item metadata, so every orchestration path shares it.
/// </summary>
internal static class OpenApiDocumentReader
{
    internal static ParsedOpenApiFile ParseOpenApiFile(OpenApiFileInput file, string rootNamespace)
    {
        var parser = SelectParser(file.Path, file.Content);
        if (parser is null)
        {
            var ext = System.IO.Path.GetExtension(file.Path);
            return new ParsedOpenApiFile(
                Document: null,
                Path: file.Path,
                ItemIdentity: file.ItemIdentity,
                RootNamespace: rootNamespace,
                SpecName: file.SpecName,
                SchemaId: file.SchemaId,
                PublishAs: file.PublishAs,
                DisplayName: file.DisplayName,
                DisplayVersion: file.DisplayVersion,
                ReadWriteSchemaHandling: file.ReadWriteSchemaHandling,
                GlobalExclude: file.GlobalExclude,
                ParseError: null,
                UnsupportedExtension: ext,
                Generate: file.Generate,
                ContentHash: file.ContentHash);
        }

        try
        {
            var doc = parser.ParseAsync(file.Content).GetAwaiter().GetResult();
            return new ParsedOpenApiFile(
                Document: doc,
                Path: file.Path,
                ItemIdentity: file.ItemIdentity,
                RootNamespace: rootNamespace,
                SpecName: file.SpecName,
                SchemaId: file.SchemaId,
                PublishAs: file.PublishAs,
                DisplayName: file.DisplayName,
                DisplayVersion: file.DisplayVersion,
                ReadWriteSchemaHandling: file.ReadWriteSchemaHandling,
                GlobalExclude: file.GlobalExclude,
                ParseError: null,
                UnsupportedExtension: null,
                Generate: file.Generate,
                ContentHash: file.ContentHash);
        }
        catch (Exception ex)
        {
            return new ParsedOpenApiFile(
                Document: null,
                Path: file.Path,
                ItemIdentity: file.ItemIdentity,
                RootNamespace: rootNamespace,
                SpecName: file.SpecName,
                SchemaId: file.SchemaId,
                PublishAs: file.PublishAs,
                DisplayName: file.DisplayName,
                DisplayVersion: file.DisplayVersion,
                ReadWriteSchemaHandling: file.ReadWriteSchemaHandling,
                GlobalExclude: file.GlobalExclude,
                ParseError: ex.Message,
                UnsupportedExtension: null,
                Generate: file.Generate,
                ContentHash: file.ContentHash);
        }
    }

    internal static IReadOnlyDictionary<string, string[]> CreateDuplicateSpecNameMap(
        ImmutableArray<OpenApiFileInput> files)
        => files
            .GroupBy(f => f.SpecName, StringComparer.Ordinal)
            .Where(g => g.Count() > 1)
            .ToDictionary(
                g => g.Key,
                g => g
                    .Select(f => f.Path)
                    .OrderBy(p => p, StringComparer.OrdinalIgnoreCase)
                    .ToArray(),
                StringComparer.Ordinal);

    private static readonly Version[] _knownVersions =
    [
        KnownOpenApiVersions.V3_0,
        KnownOpenApiVersions.V3_1,
    ];

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="version"/> matches the major/minor of any
    /// entry in <see cref="KnownOpenApiVersions"/>, accepting any patch/build suffix (e.g. 3.0.3 is
    /// considered a known 3.0 version).  Returns <see langword="false"/> for <see langword="null"/> or
    /// any version whose major.minor is not explicitly listed.
    /// </summary>
    internal static bool IsKnownVersion(Version? version) =>
        version is not null &&
        Array.Exists(_knownVersions, kv => kv.Major == version.Major && kv.Minor == version.Minor);

    /// <summary>
    /// The ordered list of parsers consulted by <see cref="SelectParser"/>.
    /// The first parser whose <see cref="IOpenApiParser.CanParse"/> returns <see langword="true"/>
    /// is used.  To support a new version with breaking structural changes, prepend a
    /// version-targeted parser here; existing parsers are unmodified.
    /// </summary>
    private static readonly IOpenApiParser[] _parsers =
    [
        new YamlOpenApiParser(),
        new JsonOpenApiParser(),
    ];

    /// <summary>
    /// Detects the serialisation format from the file extension and does a lightweight content
    /// peek for the <c>openapi</c> version field, then returns the first registered parser whose
    /// <see cref="IOpenApiParser.CanParse"/> accepts the resulting <see cref="OpenApiParserRequest"/>.
    /// Returns <see langword="null"/> if no parser accepts the file (caller emits <b>MOA005</b>).
    /// </summary>
    private static IOpenApiParser? SelectParser(string path, string content)
    {
        var format = DetectFormat(path);
        var version = PeekVersion(format, content);
        var request = new OpenApiParserRequest(format, version);
        return Array.Find(_parsers, p => p.CanParse(request));
    }

    private static OpenApiFormat DetectFormat(string path)
    {
        var ext = System.IO.Path.GetExtension(path);
        return ext.ToLowerInvariant() switch
        {
            ".yaml" or ".yml" => OpenApiFormat.Yaml,
            ".json" => OpenApiFormat.Json,
            _ => OpenApiFormat.Unknown
        };
    }

    // Lightweight regexes that extract the raw version string from the openapi field
    // without a full parse.  These run before parser selection and must work on both
    // well-formed and partially malformed documents.
    // RegexOptions.Compiled is intentionally omitted: this generator targets netstandard2.0
    // and runs inside the Roslyn analyzer host, where runtime code-gen (Compiled) can fail.
    // Each pattern is matched at most once per file so uncompiled performance is acceptable.
    private static readonly Regex _yamlVersionPattern =
        new(@"^\s*openapi\s*:\s*[""']?(\d[\d.]*)(?=[""'\s]|$)", RegexOptions.Multiline);

    private static readonly Regex _jsonVersionPattern =
        new(@"""openapi""\s*:\s*""([\d.]+)""");

    private static Version? PeekVersion(OpenApiFormat format, string content)
    {
        var regex = format == OpenApiFormat.Yaml ? _yamlVersionPattern : _jsonVersionPattern;
        var match = regex.Match(content);
        return match.Success && Version.TryParse(match.Groups[1].Value, out var v) ? v : null;
    }

    /// <summary>
    /// Derives the spec name used as a namespace segment from the file path or an explicit override.
    /// When <paramref name="explicitNamespace"/> is non-empty it is returned as-is (callers supply
    /// a valid identifier via the <c>Namespace</c> MSBuild item metadata attribute).
    /// Otherwise the file name (without extension) is converted to PascalCase: hyphens, underscores
    /// and dots are treated as word separators, e.g. <c>payment-api.yaml</c> → <c>PaymentApi</c>.
    /// </summary>
    internal static string DeriveSpecName(string filePath, string? explicitNamespace)
    {
        if (!string.IsNullOrWhiteSpace(explicitNamespace))
            return explicitNamespace!;

        var fileName = System.IO.Path.GetFileNameWithoutExtension(filePath);
        if (string.IsNullOrWhiteSpace(fileName))
            return "Api";

        return TypeMapper.ToPascalCase(fileName);
    }

    internal static string ComputeContentHash(string content)
        => Sha256Hex(content.Replace("\r\n", "\n"));

    internal static string ComputeDocumentHash(string contentHash, ReadWriteSchemaHandling readWriteSchemaHandling)
        => Sha256Hex($"{contentHash}|{readWriteSchemaHandling}");

    private static string Sha256Hex(string value)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        var bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(value));
        var sb = new System.Text.StringBuilder(32);
        for (var i = 0; i < 16; i++)
            sb.Append(bytes[i].ToString("x2", System.Globalization.CultureInfo.InvariantCulture));
        return sb.ToString();
    }
}