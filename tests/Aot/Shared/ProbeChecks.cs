using System.Net;
using System.Text;
using System.Text.Json;

namespace AotProbe;

/// <summary>
/// The HTTP checks of the probe: one or more per feature area of issue #128. Every check must pass on a
/// JIT build (the NUnit wrapper and the JIT run of scripts/aot-probe.sh verify that), so a check that
/// fails only in the native binary is an AOT gap. Requests and assertions use raw JSON so the client side
/// needs no serialization metadata of its own.
/// </summary>
public static class ProbeChecks
{
    public sealed record Check(string Area, string Name, Func<HttpClient, Task> Run)
    {
        public override string ToString() => $"{Area}: {Name}";
    }

    public sealed class ProbeFailure(string message) : Exception(message);

    public static IReadOnlyList<Check> All { get; } =
    [
        // Routing that MinimalOpenAPI does not own. In the combined phase a generated endpoint that cannot
        // be built breaks these too, because endpoints are built together on the first request.
        new("app", "application-mapped endpoint", static async client =>
        {
            using var response = await client.GetAsync("/app/health");
            await ExpectStatus(response, HttpStatusCode.OK);
            Expect(await response.Content.ReadAsStringAsync() == "healthy", "unexpected body");
        }),
        new("app", "unknown route is 404", static async client =>
        {
            using var response = await client.GetAsync("/does-not-exist");
            await ExpectStatus(response, HttpStatusCode.NotFound);
        }),

        new("json", "plain Ok<T> response", static async client =>
        {
            using var response = await client.GetAsync("/ping");
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            ExpectString(json.RootElement, "message", "pong");
        }),

        // Cookie parameters are generated but not bound (a documented limitation), and a parameter default
        // is not applied when the value is missing even on JIT; neither is asserted here.
        new("parameters", "path, query, enum query and header", static async client =>
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "/parameters/7?limit=3&state=sold-out");
            request.Headers.Add("X-Trace", "t-1");
            using var response = await client.SendAsync(request);
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            ExpectNumber(json.RootElement, "id", 7);
            ExpectNumber(json.RootElement, "limit", 3);
            ExpectString(json.RootElement, "state", "sold-out");
            ExpectString(json.RootElement, "trace", "t-1");
        }),
        new("parameters", "optional query and header omitted", static async client =>
        {
            using var response = await client.GetAsync("/parameters/7");
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            ExpectNumber(json.RootElement, "id", 7);
        }),
        new("parameters", "enum query reads the C# name", static async client =>
        {
            using var response = await client.GetAsync("/parameters/7?state=SoldOut");
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            ExpectString(json.RootElement, "state", "sold-out");
        }),
        new("parameters", "unknown enum query value is 400", static async client =>
        {
            using var response = await client.GetAsync("/parameters/7?state=unknown");
            await ExpectStatus(response, HttpStatusCode.BadRequest);
        }),
        new("parameters", "route constraint rejects a non-integer", static async client =>
        {
            using var response = await client.GetAsync("/parameters/abc");
            await ExpectStatus(response, HttpStatusCode.NotFound);
        }),

        new("json", "body with allOf, readOnly/writeOnly, enum, dictionary and array", static async client =>
        {
            using var response = await PostJson(client, "/items",
                """{"name":"pen","state":"in-stock","secret":"s3cr3t","attributes":{"color":"red"},"tags":["a","b"]}""");
            using var json = await ExpectJson(response, HttpStatusCode.Created);
            Expect(response.Headers.Location is not null, "missing Location header");
            var root = json.RootElement;
            Expect(root.TryGetProperty("id", out var id) && Guid.TryParse(id.GetString(), out _), "readOnly 'id' missing from the response");
            Expect(!root.TryGetProperty("secret", out _), "writeOnly 'secret' leaked into the response");
            ExpectString(root, "state", "in-stock");
            Expect(root.GetProperty("attributes").GetProperty("color").GetString() == "red", "dictionary not round-tripped");
            Expect(root.GetProperty("tags").GetArrayLength() == 2, "array not round-tripped");
        }),
        new("json", "malformed body is 400", static async client =>
        {
            using var response = await PostJson(client, "/items", """{"name":""");
            await ExpectStatus(response, HttpStatusCode.BadRequest);
        }),
        new("json", "body reads alternative enum spellings", static async client =>
        {
            using var response = await PostJson(client, "/items", """{"name":"pen","state":"SoldOut"}""");
            using var json = await ExpectJson(response, HttpStatusCode.Created);
            ExpectString(json.RootElement, "state", "sold-out");
        }),
        new("json", "unknown enum in body is 400", static async client =>
        {
            using var response = await PostJson(client, "/items", """{"name":"pen","state":"lost"}""");
            await ExpectStatus(response, HttpStatusCode.BadRequest);
        }),

        new("json", "schema-less problem details from the handler", static async client =>
        {
            using var response = await PostJson(client, "/items", """{"name":" ","state":"in-stock"}""");
            using var json = await ExpectJson(response, HttpStatusCode.BadRequest, "application/problem+json");
            ExpectString(json.RootElement, "title", "Invalid item");
        }),
        new("json", "Results<Ok<T>, typed problem> both branches", static async client =>
        {
            using var created = await PostJson(client, "/items", """{"name":"lamp","state":"in-stock"}""");
            using var createdJson = await ExpectJson(created, HttpStatusCode.Created);
            var id = createdJson.RootElement.GetProperty("id").GetString();

            using var found = await client.GetAsync($"/items/{id}");
            using var foundJson = await ExpectJson(found, HttpStatusCode.OK);
            ExpectString(foundJson.RootElement, "name", "lamp");

            var missingId = Guid.NewGuid().ToString();
            using var missing = await client.GetAsync($"/items/{missingId}");
            using var missingJson = await ExpectJson(missing, HttpStatusCode.NotFound, "application/problem+json");
            ExpectString(missingJson.RootElement, "itemId", missingId);
        }),
        new("json", "NoContent", static async client =>
        {
            using var response = await client.DeleteAsync($"/items/{Guid.NewGuid()}");
            await ExpectStatus(response, HttpStatusCode.NoContent);
        }),
        new("files", "file result and its problem branch", static async client =>
        {
            using var file = await client.GetAsync("/files/hello.txt");
            await ExpectStatus(file, HttpStatusCode.OK);
            Expect(file.Content.Headers.ContentType?.MediaType == "application/octet-stream", $"content type {file.Content.Headers.ContentType}");
            Expect(await file.Content.ReadAsStringAsync() == "hello", "unexpected file content");

            using var missing = await client.GetAsync("/files/missing.txt");
            using var json = await ExpectJson(missing, HttpStatusCode.NotFound, "application/problem+json");
            ExpectString(json.RootElement, "title", "File not found");
        }),

        new("multipart", "IFormFile, file list, field and nested field", static async client =>
        {
            using var form = new MultipartFormDataContent
            {
                { new ByteArrayContent(Encoding.UTF8.GetBytes("12345")), "file", "main.bin" },
                { new ByteArrayContent([1]), "attachments", "a1.bin" },
                { new ByteArrayContent([2]), "attachments", "a2.bin" },
                { new StringContent("a description"), "description" },
                { new StringContent("a title"), "metadata.title" },
            };
            using var response = await client.PostAsync("/uploads", form);
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            var root = json.RootElement;
            ExpectString(root, "fileName", "main.bin");
            ExpectNumber(root, "length", 5);
            ExpectNumber(root, "attachmentCount", 2);
            ExpectString(root, "description", "a description");
            ExpectString(root, "title", "a title");
        }),
        new("multipart", "missing required file is 400", static async client =>
        {
            using var form = new MultipartFormDataContent { { new StringContent("no file"), "description" } };
            using var response = await client.PostAsync("/uploads", form);
            await ExpectStatus(response, HttpStatusCode.BadRequest);
        }),

        new("unions", "discriminator union round-trip", static async client =>
        {
            using var circle = await PostJson(client, "/shapes", """{"kind":"circle","radius":2.5}""");
            using var circleJson = await ExpectJson(circle, HttpStatusCode.OK);
            ExpectString(circleJson.RootElement, "kind", "circle");
            Expect(circleJson.RootElement.GetProperty("radius").GetDouble() == 2.5, "radius not round-tripped");

            using var square = await PostJson(client, "/shapes", """{"side":3,"kind":"square"}""");
            using var squareJson = await ExpectJson(square, HttpStatusCode.OK);
            ExpectString(squareJson.RootElement, "kind", "square");
        }),
        new("unions", "union handler returning NoContent", static async client =>
        {
            using var response = await PostJson(client, "/shapes", """{"kind":"circle","radius":0}""");
            await ExpectStatus(response, HttpStatusCode.NoContent);
        }),
        new("unions", "unknown and missing discriminators are 400", static async client =>
        {
            using var unknown = await PostJson(client, "/shapes", """{"kind":"triangle","side":1}""");
            await ExpectStatus(unknown, HttpStatusCode.BadRequest);
            using var missing = await PostJson(client, "/shapes", """{"radius":1}""");
            await ExpectStatus(missing, HttpStatusCode.BadRequest);
        }),
        new("unions", "scalar union round-trip and rejection", static async client =>
        {
            using var number = await PostJson(client, "/scalars", "42");
            await ExpectStatus(number, HttpStatusCode.OK);
            Expect(await number.Content.ReadAsStringAsync() == "42", "int case not round-tripped");

            using var boolean = await PostJson(client, "/scalars", "true");
            await ExpectStatus(boolean, HttpStatusCode.OK);
            Expect(await boolean.Content.ReadAsStringAsync() == "true", "bool case not round-tripped");

            using var text = await PostJson(client, "/scalars", "\"text\"");
            await ExpectStatus(text, HttpStatusCode.BadRequest);
        }),

        new("configuration", "endpoint configuration base adds a filter", static async client =>
        {
            using var response = await client.GetAsync("/configured");
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            Expect(response.Headers.TryGetValues("X-Configured", out var values) && values.Single() == "yes", "endpoint filter did not run");
        }),

        new("publishing", "MapOpenApiSchemas serves the authored document", static async client =>
        {
            using var response = await client.GetAsync("/openapi/json.yaml");
            await ExpectStatus(response, HttpStatusCode.OK);
            Expect((await response.Content.ReadAsStringAsync()).Contains("Native AOT probe - JSON", StringComparison.Ordinal), "unexpected document");
        }),
    ];

    /// <summary>
    /// Runs <paramref name="checks"/> and prints one <c>[PASS]</c>/<c>[FAIL]</c> line each, prefixed with
    /// <paramref name="phase"/>; returns the number of failures.
    /// </summary>
    public static async Task<int> RunAsync(HttpClient client, IEnumerable<Check> checks, string phase, TextWriter output)
    {
        var failures = 0;
        foreach (var check in checks)
        {
            try
            {
                await check.Run(client);
                output.WriteLine($"[PASS] {phase} | {check.Area} | {check.Name}");
            }
            catch (Exception ex)
            {
                failures++;
                var message = ex is ProbeFailure ? ex.Message : $"{ex.GetType().Name}: {ex.Message}";
                output.WriteLine($"[FAIL] {phase} | {check.Area} | {check.Name} | {message.ReplaceLineEndings(" ")}");
            }
        }

        return failures;
    }

    private static Task<HttpResponseMessage> PostJson(HttpClient client, string path, string json)
        => client.PostAsync(path, new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task ExpectStatus(HttpResponseMessage response, HttpStatusCode expected)
    {
        if (response.StatusCode == expected)
        {
            return;
        }

        var detail = response.Headers.TryGetValues(ProbeApp.ExceptionHeader, out var exception)
            ? $" ({string.Join(" ", exception)})"
            : string.Empty;
        var body = await response.Content.ReadAsStringAsync();
        throw new ProbeFailure($"expected {(int)expected}, got {(int)response.StatusCode}{detail}{(body.Length > 0 ? $": {Truncate(body)}" : string.Empty)}");
    }

    private static async Task<JsonDocument> ExpectJson(HttpResponseMessage response, HttpStatusCode expected, string mediaType = "application/json")
    {
        await ExpectStatus(response, expected);
        var actual = response.Content.Headers.ContentType?.MediaType;
        Expect(actual == mediaType, $"expected content type {mediaType}, got {actual}");
        return JsonDocument.Parse(await response.Content.ReadAsStringAsync());
    }

    private static void ExpectString(JsonElement element, string property, string expected)
    {
        Expect(element.TryGetProperty(property, out var value), $"missing '{property}'");
        Expect(value.ValueKind == JsonValueKind.String && value.GetString() == expected, $"'{property}' is {value.GetRawText()}, expected \"{expected}\"");
    }

    private static void ExpectNumber(JsonElement element, string property, long expected)
    {
        Expect(element.TryGetProperty(property, out var value), $"missing '{property}'");
        Expect(value.ValueKind == JsonValueKind.Number && value.GetInt64() == expected, $"'{property}' is {value.GetRawText()}, expected {expected}");
    }

    private static void Expect(bool condition, string message)
    {
        if (!condition)
        {
            throw new ProbeFailure(message);
        }
    }

    private static string Truncate(string text) => text.Length <= 300 ? text.ReplaceLineEndings(" ") : text[..300].ReplaceLineEndings(" ") + "…";
}