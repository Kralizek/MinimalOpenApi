using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Microsoft.Extensions.Options;

using MinimalOpenAPI;

using HttpJsonOptions = Microsoft.AspNetCore.Http.Json.JsonOptions;

namespace MinimalOpenAPI.Runtime.Tests;

/// <summary>
/// <see cref="ServiceCollectionExtensions.AddGeneratedJsonTypeInfoResolver"/>, which generated DI registration calls
/// with each document's generated JSON context (#128).
/// </summary>
[TestFixture]
public class GeneratedJsonTypeInfoResolverTests
{
    [TearDown]
    public void TearDown() => ServiceCollectionExtensions.ResetForTesting();

    [Test]
    public void TheContextIsAddedOnceBeforeTheReflectionResolver()
    {
        RegisterGeneratedContext();
        var services = new ServiceCollection();
        services.AddMinimalOpenApi();
        services.AddMinimalOpenApi();

        var chain = Options(services).TypeInfoResolverChain;

        Assert.That(chain, Has.Exactly(1).SameAs(GeneratedJsonContext.Default));
        Assert.That(chain.IndexOf(GeneratedJsonContext.Default), Is.LessThan(IndexOfReflection(chain)));
        Assert.That(Options(services).GetTypeInfo(typeof(Payload)).OriginatingResolver, Is.SameAs(GeneratedJsonContext.Default));
    }

    [Test]
    public void AnApplicationContextRegisteredBeforeKeepsPrecedence()
    {
        RegisterGeneratedContext();
        var services = new ServiceCollection();
        services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolverChain.Insert(0, ApplicationJsonContext.Default));
        services.AddMinimalOpenApi();

        var chain = Options(services).TypeInfoResolverChain;

        Assert.That(chain.IndexOf(ApplicationJsonContext.Default), Is.LessThan(chain.IndexOf(GeneratedJsonContext.Default)));
        Assert.That(Options(services).GetTypeInfo(typeof(Payload)).OriginatingResolver, Is.SameAs(ApplicationJsonContext.Default));
    }

    [Test]
    public void ResolverModifiersRegisteredAfterApplyToGeneratedMetadata()
    {
        RegisterGeneratedContext();
        var services = new ServiceCollection();
        services.AddMinimalOpenApi();
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.TypeInfoResolver = options.SerializerOptions.TypeInfoResolver!.WithAddedModifier(RenameName));

        var typeInfo = Options(services).GetTypeInfo(typeof(Payload));

        Assert.That(typeInfo.OriginatingResolver, Is.SameAs(GeneratedJsonContext.Default));
        Assert.That(typeInfo.Properties.Select(p => p.Name), Does.Contain("renamed"));
    }

    /// <summary>
    /// The generated context is added by a configuration that runs before every other one, so a modifier wrapped
    /// around the resolver before <c>AddMinimalOpenApi()</c> wraps the context too, and generated metadata, not
    /// reflection, answers, as under Native AOT.
    /// </summary>
    [Test]
    public void ResolverModifiersRegisteredBeforeApplyToGeneratedMetadata()
    {
        RegisterGeneratedContext();
        var services = new ServiceCollection();
        services.ConfigureHttpJsonOptions(options =>
            options.SerializerOptions.TypeInfoResolver = options.SerializerOptions.TypeInfoResolver!.WithAddedModifier(RenameName));
        services.AddMinimalOpenApi();

        var typeInfo = Options(services).GetTypeInfo(typeof(Payload));

        Assert.That(typeInfo.OriginatingResolver, Is.SameAs(GeneratedJsonContext.Default));
        Assert.That(typeInfo.Properties.Select(p => p.Name), Does.Contain("renamed"));
    }

    /// <summary>
    /// An application that replaces the resolver keeps it first; the generated context is appended after it, so its
    /// payloads keep generated metadata (reflection was replaced too).
    /// </summary>
    [TestCase(true)]
    [TestCase(false)]
    public void ReplacedResolversKeepPrecedenceAndTheContextIsAppended(bool configureBefore)
    {
        RegisterGeneratedContext();
        var services = new ServiceCollection();
        if (configureBefore)
            services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolver = ApplicationJsonContext.Default);
        services.AddMinimalOpenApi();
        if (!configureBefore)
            services.ConfigureHttpJsonOptions(options => options.SerializerOptions.TypeInfoResolver = ApplicationJsonContext.Default);

        var chain = Options(services).TypeInfoResolverChain;

        Assert.That(chain, Is.EqualTo(new IJsonTypeInfoResolver[] { ApplicationJsonContext.Default, GeneratedJsonContext.Default }));
    }

    [TestCase(true)]
    [TestCase(false)]
    public void ConvertersOfTheOptionsApplyToGeneratedMetadata(bool configureBefore)
    {
        RegisterGeneratedContext();
        var services = new ServiceCollection();
        if (configureBefore)
            services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new FixedDateConverter()));
        services.AddMinimalOpenApi();
        if (!configureBefore)
            services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new FixedDateConverter()));

        var options = Options(services);
        var json = JsonSerializer.Serialize(new Payload { Name = "x", When = DateTimeOffset.UnixEpoch }, options.GetTypeInfo(typeof(Payload)));

        Assert.That(options.GetTypeInfo(typeof(Payload)).OriginatingResolver, Is.SameAs(GeneratedJsonContext.Default));
        Assert.That(json, Is.EqualTo("""{"name":"x","when":"fixed"}"""));
    }

    private static void RegisterGeneratedContext()
        => ServiceCollectionExtensions.RegisterGeneratedServices(
            static services => ServiceCollectionExtensions.AddGeneratedJsonTypeInfoResolver(services, GeneratedJsonContext.Default));

    private static JsonSerializerOptions Options(IServiceCollection services)
        => services.BuildServiceProvider().GetRequiredService<IOptions<HttpJsonOptions>>().Value.SerializerOptions;

    private static int IndexOfReflection(IList<IJsonTypeInfoResolver> chain)
    {
        for (var i = 0; i < chain.Count; i++)
        {
            if (chain[i] is DefaultJsonTypeInfoResolver)
                return i;
        }

        return int.MaxValue;
    }

    private static void RenameName(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(Payload))
            return;
        foreach (var property in typeInfo.Properties)
        {
            if (property.Name == "name")
                property.Name = "renamed";
        }
    }

    private sealed class FixedDateConverter : JsonConverter<DateTimeOffset>
    {
        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) => DateTimeOffset.UnixEpoch;

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) => writer.WriteStringValue("fixed");
    }
}

public sealed class Payload
{
    public string? Name { get; init; }

    public DateTimeOffset When { get; init; }
}

[JsonSerializable(typeof(Payload))]
internal sealed partial class GeneratedJsonContext : JsonSerializerContext;

[JsonSerializable(typeof(Payload))]
internal sealed partial class ApplicationJsonContext : JsonSerializerContext;