using System.Text.Json.Serialization;

namespace AotProbe;

/// <summary>
/// The application's own serializer context in the AutoJson layouts: only the application's types.
/// MinimalOpenAPI's types come from the generated, self-registering contexts (experiment 4).
/// </summary>
[JsonSerializable(typeof(AppInfo))]
[JsonSerializable(typeof(AppValidated))]
[JsonSerializable(typeof(string))]
internal sealed partial class AppJsonContext : JsonSerializerContext;