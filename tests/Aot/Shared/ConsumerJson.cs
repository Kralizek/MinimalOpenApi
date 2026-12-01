using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using Microsoft.AspNetCore.Http.Json;

namespace AotProbe;

/// <summary>An application-owned type, served by an endpoint the application maps itself.</summary>
public sealed record AppInfo(string Name, int Documents);

/// <summary>
/// Experiment 4 (#128): JSON customizations a consumer applies after <c>AddMinimalOpenApi()</c>. They must keep
/// working on top of MinimalOpenAPI's metadata, on JIT and under Native AOT:
/// <list type="bullet">
///   <item>a converter in the options (writes <see cref="DateTimeOffset"/> as Unix seconds);</item>
///   <item>a resolver modifier on a generated contract (upper-cases <c>Pong.Message</c>);</item>
///   <item>a serializer context of the application's own types (where the layout has one).</item>
/// </list>
/// </summary>
public static class ConsumerJson
{
    /// <summary>The resolver chain as the consumer saw it, before wrapping it with its modifier.</summary>
    public sealed class ResolverChainSnapshot
    {
        public IReadOnlyList<string> Resolvers { get; set; } = [];
    }

    public static void Configure(IServiceCollection services)
    {
        services.AddSingleton<ResolverChainSnapshot>();
        services.AddOptions<JsonOptions>().Configure<ResolverChainSnapshot>(static (options, snapshot) =>
        {
            var serializer = options.SerializerOptions;
#if AUTO_JSON
            // The application's own context; MinimalOpenAPI's contexts are registered by MinimalOpenAPI.
            serializer.TypeInfoResolverChain.Insert(0, AppJsonContext.Default);
#elif !SINGLE_PROJECT
            // The hand-maintained context of today's AOT setup: the application's and MinimalOpenAPI's types.
            serializer.TypeInfoResolverChain.Insert(0, ProbeJsonContext.Default);
#endif
            serializer.Converters.Add(new UnixSecondsConverter());
            snapshot.Resolvers = [.. serializer.TypeInfoResolverChain.Select(static r => r.GetType().FullName ?? r.GetType().Name)];
            serializer.TypeInfoResolver = serializer.TypeInfoResolver?.WithAddedModifier(UpperCasePongMessage);
        });
    }

    private static void UpperCasePongMessage(JsonTypeInfo typeInfo)
    {
        if (typeInfo.Type != typeof(Json.Contracts.Pong))
        {
            return;
        }

        foreach (var property in typeInfo.Properties.Where(static p => p.Name == "message"))
        {
            var get = property.Get!;
            property.Get = target => (get(target) as string)?.ToUpperInvariant();
        }
    }

    private sealed class UnixSecondsConverter : JsonConverter<DateTimeOffset>
    {
        public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
            => DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64());

        public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
            => writer.WriteNumberValue(value.ToUnixTimeSeconds());
    }
}

/// <summary>
/// The body of <c>/app/validated</c>, a user-authored endpoint equivalent to the generated <c>validate</c>
/// operation's body constraint: the baseline that #151 compares generated endpoints with.
/// </summary>
public sealed record AppValidated([property: System.ComponentModel.DataAnnotations.MinLength(3)] string Name);