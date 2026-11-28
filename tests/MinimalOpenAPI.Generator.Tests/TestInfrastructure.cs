using System.Text;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace MinimalOpenAPI.Generator.Tests;

/// <summary>A test implementation of IAdditionalText.</summary>
internal sealed class TestAdditionalText : AdditionalText
{
    private readonly string _content;

    public TestAdditionalText(string path, string content)
    {
        Path = path;
        _content = content;
    }

    public override string Path { get; }

    public override SourceText? GetText(CancellationToken cancellationToken = default)
        => SourceText.From(_content, Encoding.UTF8);
}

/// <summary>A test implementation of AnalyzerConfigOptionsProvider.</summary>
internal sealed class TestAnalyzerConfigOptionsProvider : AnalyzerConfigOptionsProvider
{
    private readonly AdditionalText[] _additionalTexts;
    private readonly string _rootNamespace;
    private readonly string _metadataKey;
    private readonly string _namespaceMetadataKey;
    private readonly string _schemaIdMetadataKey;
    private readonly string _publishAsMetadataKey;
    private readonly string _displayNameMetadataKey;
    private readonly string _displayVersionMetadataKey;
    private readonly string _readWriteSchemaHandlingMetadataKey;
    private readonly string _namespaceKey;
    private readonly string? _specNameOverride;
    private readonly IReadOnlyDictionary<string, string> _specNameOverridesByFilePath;
    private readonly string? _schemaIdOverride;
    private readonly string? _publishAs;
    private readonly string? _displayName;
    private readonly string? _displayVersion;
    private readonly string? _readWriteSchemaHandling;
    private readonly IReadOnlyDictionary<string, string> _globalExclusions;
    private readonly IReadOnlyList<(string? OpenApiFile, string? Include, string? IncludeStatusCodes, string? ExcludeStatusCodes)> _handlers;
    private readonly IReadOnlyDictionary<string, string> _globalProperties;
    private readonly IReadOnlyDictionary<string, string> _itemMetadata;
    private readonly IReadOnlyDictionary<AdditionalText, IReadOnlyDictionary<string, string>> _extraMetadata;

    public TestAnalyzerConfigOptionsProvider(
        AdditionalText[] additionalTexts,
        string rootNamespace,
        string metadataKey,
        string namespaceMetadataKey,
        string schemaIdMetadataKey,
        string publishAsMetadataKey,
        string displayNameMetadataKey,
        string displayVersionMetadataKey,
        string readWriteSchemaHandlingMetadataKey,
        string namespaceKey,
        string? specNameOverride = null,
        IReadOnlyDictionary<string, string>? specNameOverridesByFilePath = null,
        string? schemaId = null,
        string? publishAs = null,
        string? displayName = null,
        string? displayVersion = null,
        string? readWriteSchemaHandling = null,
        IReadOnlyDictionary<string, string>? globalExclusionsByFile = null,
        IReadOnlyList<(string? OpenApiFile, string? Include, string? IncludeStatusCodes, string? ExcludeStatusCodes)>? handlers = null,
        IReadOnlyDictionary<string, string>? globalProperties = null,
        IReadOnlyDictionary<string, string>? itemMetadata = null,
        IReadOnlyDictionary<AdditionalText, IReadOnlyDictionary<string, string>>? extraMetadata = null)
    {
        _additionalTexts = additionalTexts;
        _rootNamespace = rootNamespace;
        _metadataKey = metadataKey;
        _namespaceMetadataKey = namespaceMetadataKey;
        _schemaIdMetadataKey = schemaIdMetadataKey;
        _publishAsMetadataKey = publishAsMetadataKey;
        _displayNameMetadataKey = displayNameMetadataKey;
        _displayVersionMetadataKey = displayVersionMetadataKey;
        _readWriteSchemaHandlingMetadataKey = readWriteSchemaHandlingMetadataKey;
        _namespaceKey = namespaceKey;
        _specNameOverride = specNameOverride;
        _specNameOverridesByFilePath = specNameOverridesByFilePath is null
            ? new Dictionary<string, string>(StringComparer.Ordinal)
            : new Dictionary<string, string>(specNameOverridesByFilePath, StringComparer.Ordinal);
        _schemaIdOverride = schemaId;
        _publishAs = publishAs;
        _displayName = displayName;
        _displayVersion = displayVersion;
        _readWriteSchemaHandling = readWriteSchemaHandling;
        _globalExclusions = globalExclusionsByFile ?? new Dictionary<string, string>();
        _handlers = handlers ?? [];
        _globalProperties = globalProperties ?? new Dictionary<string, string>();
        _itemMetadata = itemMetadata ?? new Dictionary<string, string>();
        _extraMetadata = extraMetadata ?? new Dictionary<AdditionalText, IReadOnlyDictionary<string, string>>();
    }

    public override AnalyzerConfigOptions GlobalOptions
    {
        get
        {
            var options = new Dictionary<string, string> { [_namespaceKey] = _rootNamespace };
            foreach (var property in _globalProperties)
                options[$"build_property.{property.Key}"] = property.Value;
            return new TestAnalyzerConfigOptions(options);
        }
    }

    public override AnalyzerConfigOptions GetOptions(SyntaxTree tree)
        => new TestAnalyzerConfigOptions(new Dictionary<string, string>());

    public override AnalyzerConfigOptions GetOptions(AdditionalText textFile)
    {
        if (_extraMetadata.TryGetValue(textFile, out var extra))
            return new TestAnalyzerConfigOptions(new Dictionary<string, string>(extra));

        var handlerIndex = Array.FindIndex(_additionalTexts, t => ReferenceEquals(t, textFile)) - (_additionalTexts.Length - _handlers.Count);
        if (handlerIndex >= 0)
        {
            var item = _handlers[handlerIndex];
            return new TestAnalyzerConfigOptions(new Dictionary<string, string>
            {
                ["build_metadata.AdditionalFiles.MinimalOpenApiHandler"] = "true",
                ["build_metadata.AdditionalFiles.MinimalOpenApiHandlerOpenApiFile"] = item.OpenApiFile ?? "",
                ["build_metadata.AdditionalFiles.MinimalOpenApiHandlerInclude"] = item.Include ?? "",
                ["build_metadata.AdditionalFiles.MinimalOpenApiHandlerIncludeStatusCodes"] = item.IncludeStatusCodes ?? "",
                ["build_metadata.AdditionalFiles.MinimalOpenApiHandlerExcludeStatusCodes"] = item.ExcludeStatusCodes ?? "",
            });
        }
        var isOpenApi = _additionalTexts.Any(t => ReferenceEquals(t, textFile));

        var options = new Dictionary<string, string>
        {
            [_metadataKey] = isOpenApi ? "true" : "false",
            ["build_metadata.AdditionalFiles.MinimalOpenApiFileIdentity"] = textFile.Path
        };

        if (isOpenApi && _specNameOverridesByFilePath.TryGetValue(textFile.Path, out var namespaceOverride))
            options[_namespaceMetadataKey] = namespaceOverride;
        else if (isOpenApi && _specNameOverride is not null)
            options[_namespaceMetadataKey] = _specNameOverride;

        if (isOpenApi)
        {
            foreach (var metadata in _itemMetadata)
                options[$"build_metadata.AdditionalFiles.{metadata.Key}"] = metadata.Value;
        }

        if (isOpenApi && _schemaIdOverride is not null)
            options[_schemaIdMetadataKey] = _schemaIdOverride;

        if (isOpenApi && _publishAs is not null)
            options[_publishAsMetadataKey] = _publishAs;

        if (isOpenApi && _displayName is not null)
            options[_displayNameMetadataKey] = _displayName;

        if (isOpenApi && _displayVersion is not null)
            options[_displayVersionMetadataKey] = _displayVersion;

        if (isOpenApi && _readWriteSchemaHandling is not null)
            options[_readWriteSchemaHandlingMetadataKey] = _readWriteSchemaHandling;

        if (isOpenApi && _globalExclusions.TryGetValue(textFile.Path, out var exclusions))
            options["build_metadata.AdditionalFiles.MinimalOpenApiExcludeStatusCodesFromHandlers"] = exclusions;

        return new TestAnalyzerConfigOptions(options);
    }
}

/// <summary>A test implementation of AnalyzerConfigOptions.</summary>
internal sealed class TestAnalyzerConfigOptions : AnalyzerConfigOptions
{
    private readonly Dictionary<string, string> _options;

    public TestAnalyzerConfigOptions(Dictionary<string, string> options)
        => _options = options;

    public override bool TryGetValue(string key, out string value)
    {
        if (_options.TryGetValue(key, out var v))
        {
            value = v!;
            return true;
        }
        value = string.Empty;
        return false;
    }
}