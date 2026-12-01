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
    /// <param name="NeedsVisibleEndpoints">
    /// The check needs MinimalOpenAPI's endpoints to be visible to other source generators (ASP.NET Core's
    /// validation generator). In layouts where they are not (<see cref="ProbeApp.EndpointsVisibleToGenerators"/>),
    /// its failure reproduces #151 and is reported as an expected failure (XFAIL), not counted.
    /// </param>
    /// <param name="NeedsInternalParameterValidation">
    /// The check also needs ASP.NET Core to validate <c>internal</c> <c>[AsParameters]</c> types, which
    /// MinimalOpenAPI's grouped-parameter binding models are: .NET 11 does, .NET 10's validation generator
    /// skips them (verified with user-authored types). On .NET 10 its failure is expected (XFAIL).
    /// </param>
    public sealed record Check(string Area, string Name, Func<HttpClient, Task> Run, bool NeedsVisibleEndpoints = false, bool NeedsInternalParameterValidation = false)
    {
        public override string ToString() => $"{Area}: {Name}";

        /// <summary>Whether this check is expected to fail in this layout and runtime.</summary>
        public bool ExpectedToFail
            => (NeedsVisibleEndpoints && !ProbeApp.EndpointsVisibleToGenerators)
               || (NeedsInternalParameterValidation && Environment.Version.Major < 11);
    }

    /// <summary>The outcome of a set of checks.</summary>
    public readonly record struct Result(int Passed, int Failed, int ExpectedFailures)
    {
        public static Result operator +(Result left, Result right)
            => new(left.Passed + right.Passed, left.Failed + right.Failed, left.ExpectedFailures + right.ExpectedFailures);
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
            // "pong", upper-cased by the consumer's resolver modifier (ConsumerJson).
            ExpectString(json.RootElement, "message", "PONG");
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
                """{"name":"pen","state":"in-stock","secret":"s3cr3t","attributes":{"color":"red"},"tags":["a","b"],"price":{"amount":9.5,"currency":"EUR"}}""");
            using var json = await ExpectJson(response, HttpStatusCode.Created);
            Expect(response.Headers.Location is not null, "missing Location header");
            var root = json.RootElement;
            Expect(root.TryGetProperty("id", out var id) && Guid.TryParse(id.GetString(), out _), "readOnly 'id' missing from the response");
            Expect(!root.TryGetProperty("secret", out _), "writeOnly 'secret' leaked into the response");
            ExpectString(root, "state", "in-stock");
            Expect(root.GetProperty("attributes").GetProperty("color").GetString() == "red", "dictionary not round-tripped");
            Expect(root.GetProperty("tags").GetArrayLength() == 2, "array not round-tripped");
        }),
        new("json", "consumer-owned mapped type (MinimalOpenApiType) round-trip", static async client =>
        {
            using var response = await PostJson(client, "/items", """{"name":"lamp","state":"in-stock","price":{"amount":9.5,"currency":"EUR"}}""");
            using var json = await ExpectJson(response, HttpStatusCode.Created);
            var price = json.RootElement.GetProperty("price");
            Expect(price.GetProperty("amount").GetDouble() == 9.5, $"price.amount is {price}");
            ExpectString(price, "currency", "EUR");
        }),
        new("json", "consumer converter in the options applies to generated contracts", static async client =>
        {
            using var response = await PostJson(client, "/items", """{"name":"clock","state":"in-stock"}""");
            using var json = await ExpectJson(response, HttpStatusCode.Created);
            // CreatedAt is the Unix epoch; the consumer's converter writes DateTimeOffset as Unix seconds.
            ExpectNumber(json.RootElement, "createdAt", 0);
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

        // Experiment 5: the generated complex [FromForm] record and individually bound form parameters
        // (MultipartParameterMapping) must behave identically.
        .. MultipartChecks("multipart", "/uploads"),
        .. MultipartChecks("multipart-params", MultipartParameterMapping.Path),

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

        // A second contracts library in the split layouts; inline request, response and problem types.
        new("catalog", "inline request and nested inline response", static async client =>
        {
            using var response = await PostJson(client, "/catalog", """{"sku":"S-1","variants":[{"color":"red","stock":2},{"color":"blue"}]}""");
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            ExpectString(json.RootElement, "sku", "S-1");
            ExpectNumber(json.RootElement, "variantCount", 2);
            Expect(json.RootElement.GetProperty("summary").GetProperty("colors").GetArrayLength() == 2, "nested inline object not serialized");
        }),
        new("catalog", "typed problem with an inline schema", static async client =>
        {
            using var response = await PostJson(client, "/catalog", """{"sku":"taken","variants":[]}""");
            using var json = await ExpectJson(response, HttpStatusCode.Conflict, "application/problem+json");
            ExpectString(json.RootElement, "sku", "taken");
            ExpectString(json.RootElement, "reason", "The SKU exists.");
        }),

        // Experiment 6 (#151): AddValidation enforces the generated constraints only when its source generator
        // sees the endpoints. Binding failures (an unknown enum) are the framework's and work everywhere.
        new("validation", "valid request", static async client =>
        {
            using var response = await client.SendAsync(Validated("abcd", "?search=xy&level=premium", "3", """{"name":"Alice","age":30,"tags":["a"]}"""));
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            ExpectString(json.RootElement, "name", "Alice");
        }),
        new("validation", "unknown enum query value is 400", static async client =>
        {
            using var response = await client.SendAsync(Validated("abcd", "?level=gold", "3", """{"name":"Alice"}"""));
            await ExpectStatus(response, HttpStatusCode.BadRequest);
        }),
        new("validation", "DTO minLength is enforced", static async client =>
        {
            using var response = await client.SendAsync(Validated("abcd", string.Empty, "3", """{"name":"Al"}"""));
            await ExpectValidationErrors(response);
        }, NeedsVisibleEndpoints: true),
        new("validation", "DTO range is enforced", static async client =>
        {
            using var response = await client.SendAsync(Validated("abcd", string.Empty, "3", """{"name":"Alice","age":200}"""));
            await ExpectValidationErrors(response);
        }, NeedsVisibleEndpoints: true),
        new("validation", "DTO maxItems is enforced", static async client =>
        {
            using var response = await client.SendAsync(Validated("abcd", string.Empty, "3", """{"name":"Alice","tags":["a","b","c"]}"""));
            await ExpectValidationErrors(response);
        }, NeedsVisibleEndpoints: true),
        new("validation", "grouped query parameter minLength is enforced", static async client =>
        {
            using var response = await client.SendAsync(Validated("abcd", "?search=x", "3", """{"name":"Alice"}"""));
            await ExpectValidationErrors(response);
        }, NeedsVisibleEndpoints: true, NeedsInternalParameterValidation: true),
        new("validation", "grouped header parameter range is enforced", static async client =>
        {
            using var response = await client.SendAsync(Validated("abcd", string.Empty, "11", """{"name":"Alice"}"""));
            await ExpectValidationErrors(response);
        }, NeedsVisibleEndpoints: true, NeedsInternalParameterValidation: true),
        new("validation", "same error response as the equivalent user-authored endpoint", static async client =>
        {
            using var baseline = await PostJson(client, "/app/validated", """{"name":"Al"}""");
            var expected = await ExpectValidationErrors(baseline);
            using var response = await client.SendAsync(Validated("abcd", string.Empty, "3", """{"name":"Al"}"""));
            var actual = await ExpectValidationErrors(response);
            Expect(actual == expected, $"MinimalOpenAPI endpoint: {actual}; user-authored endpoint: {expected}");
        }, NeedsVisibleEndpoints: true),
        new("validation", "user-authored endpoint is validated (baseline)", static async client =>
        {
            using var response = await PostJson(client, "/app/validated", """{"name":"Al"}""");
            await ExpectValidationErrors(response);
        }),

        // Experiment 4: the application's own context and MinimalOpenAPI's metadata compose.
        new("app", "application type through the application's serializer context", static async client =>
        {
            using var response = await client.GetAsync("/app/info");
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            ExpectString(json.RootElement, "name", "probe");
        }),
        new("app", "resolver chain: consumer first, no duplicates, reflection last", static async client =>
        {
            var chain = await JsonResolvers(client);
            Expect(chain.Distinct(StringComparer.Ordinal).Count() == chain.Count, $"duplicate resolvers: {string.Join(", ", chain)}");
#if AUTO_JSON
            Expect(chain.FirstOrDefault() == "AotProbe.AppJsonContext", $"the consumer's context is not first: {string.Join(", ", chain)}");
#elif !SINGLE_PROJECT
            Expect(chain.FirstOrDefault() == "AotProbe.ProbeJsonContext", $"the consumer's context is not first: {string.Join(", ", chain)}");
#endif
            if (JsonSerializer.IsReflectionEnabledByDefault)
            {
                Expect(chain.LastOrDefault() == "System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver",
                    $"reflection is not the last resolver: {string.Join(", ", chain)}");
            }
        }),
        new("json", "generated serializer context registered once (AutoJson layouts)", static async client =>
        {
            var chain = await JsonResolvers(client);
#if AUTO_JSON
            Expect(chain.Count(static r => r == "AotProbe.Json.Endpoints.JsonMinimalOpenApiJsonContext") == 1,
                $"AotProbe.Json.Endpoints.MinimalOpenApiJsonContext is not registered exactly once: {string.Join(", ", chain)}");
#else
            Expect(!chain.Any(static r => r.EndsWith("MinimalOpenApiJsonContext", StringComparison.Ordinal)), "unexpected generated context");
#endif
        }),
    ];

    private static HttpRequestMessage Validated(string code, string query, string count, string body)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/validated/{code}{query}")
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Add("X-Count", count);
        return request;
    }

    /// <summary>A 400 whose body lists validation errors; returns (content type, error count) for comparisons.</summary>
    private static async Task<(string? ContentType, int Errors)> ExpectValidationErrors(HttpResponseMessage response)
    {
        await ExpectStatus(response, HttpStatusCode.BadRequest);
        var body = await response.Content.ReadAsStringAsync();
        var contentType = response.Content.Headers.ContentType?.MediaType;
        Expect(body.Length > 0, $"empty 400 ({contentType})");
        using var json = JsonDocument.Parse(body);
        Expect(json.RootElement.TryGetProperty("errors", out var errors) && errors.EnumerateObject().Any(), $"no validation errors in {contentType}: {Truncate(body)}");
        return (contentType, errors.EnumerateObject().Count());
    }

    private static async Task<List<string>> JsonResolvers(HttpClient client)
    {
        using var response = await client.GetAsync("/app/json-resolvers");
        await ExpectStatus(response, HttpStatusCode.OK);
        return [.. (await response.Content.ReadAsStringAsync()).Split(',', StringSplitOptions.RemoveEmptyEntries)];
    }

    /// <summary>The multipart scenarios, for one endpoint.</summary>
    private static IEnumerable<Check> MultipartChecks(string area, string path)
    {
        yield return new(area, "file, file list, enum, integer, string list, field and nested fields", async client =>
        {
            using var response = await client.PostAsync(path, Form(
                ("file", "main.bin", "12345"), ("attachments", "a1.bin", "1"), ("attachments", "a2.bin", "2"),
                ("category", null, "user-docs"), ("count", null, "3"), ("labels", null, "x"), ("labels", null, "y"),
                ("description", null, "a description"), ("metadata.title", null, "a title"), ("metadata.rank", null, "7")));
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            var root = json.RootElement;
            ExpectString(root, "fileName", "main.bin");
            ExpectNumber(root, "length", 5);
            ExpectNumber(root, "attachmentCount", 2);
            ExpectString(root, "category", "user-docs");
            ExpectNumber(root, "count", 3);
            Expect(root.GetProperty("labels").GetArrayLength() == 2, $"labels: {root.GetProperty("labels")}");
            ExpectString(root, "description", "a description");
            ExpectString(root, "title", "a title");
            ExpectNumber(root, "rank", 7);
        });
        yield return new(area, "generated enum reads its C# name", async client =>
        {
            using var response = await client.PostAsync(path, Form(("file", "f.bin", "1"), ("category", null, "UserDocs"), ("count", null, "1")));
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            ExpectString(json.RootElement, "category", "user-docs");
        });
        yield return new(area, "required fields only", async client =>
        {
            using var response = await client.PostAsync(path, Form(("file", "f.bin", "1"), ("category", null, "images"), ("count", null, "1")));
            using var json = await ExpectJson(response, HttpStatusCode.OK);
            var root = json.RootElement;
            ExpectNumber(root, "attachmentCount", 0);
            Expect(!root.TryGetProperty("labels", out var labels) || labels.ValueKind == JsonValueKind.Null, $"labels: {labels}");
            Expect(!root.TryGetProperty("title", out var title) || title.ValueKind == JsonValueKind.Null, $"title: {title}");
        });
        yield return new(area, "missing file is a validation problem", async client =>
        {
            using var response = await client.PostAsync(path, Form(("category", null, "images"), ("count", null, "1")));
            await ExpectValidationProblem(response, "file");
        });
        yield return new(area, "missing count is a validation problem", async client =>
        {
            using var response = await client.PostAsync(path, Form(("file", "f.bin", "1"), ("category", null, "images")));
            await ExpectValidationProblem(response, "count");
        });
        yield return new(area, "form without any field lists every required field", async client =>
        {
            using var response = await client.PostAsync(path, Form(("unrelated", null, "x")));
            await ExpectValidationProblem(response, "file", "category", "count");
        });
        yield return new(area, "unknown enum value is 400", async client =>
        {
            using var response = await client.PostAsync(path, Form(("file", "f.bin", "1"), ("category", null, "videos"), ("count", null, "1")));
            await ExpectStatus(response, HttpStatusCode.BadRequest);
        });
        yield return new(area, "non-integer count is 400", async client =>
        {
            using var response = await client.PostAsync(path, Form(("file", "f.bin", "1"), ("category", null, "images"), ("count", null, "three")));
            await ExpectStatus(response, HttpStatusCode.BadRequest);
        });
    }

    private static MultipartFormDataContent Form(params (string Name, string? FileName, string Value)[] parts)
    {
        var form = new MultipartFormDataContent();
        foreach (var (name, fileName, value) in parts)
        {
            if (fileName is null)
            {
                form.Add(new StringContent(value), name);
            }
            else
            {
                form.Add(new ByteArrayContent(Encoding.UTF8.GetBytes(value)), name, fileName);
            }
        }

        return form;
    }

    private static async Task ExpectValidationProblem(HttpResponseMessage response, params string[] fields)
    {
        using var json = await ExpectJson(response, HttpStatusCode.BadRequest, "application/problem+json");
        Expect(json.RootElement.TryGetProperty("errors", out var errors), $"no 'errors' in {json.RootElement}");
        var keys = errors.EnumerateObject().Select(static p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Expect(fields.All(keys.Contains) && keys.Count == fields.Length, $"errors are [{string.Join(", ", keys)}], expected [{string.Join(", ", fields)}]");
    }

    /// <summary>
    /// Runs <paramref name="checks"/> and prints one line each, prefixed with <paramref name="phase"/>:
    /// <c>[PASS]</c>, <c>[FAIL]</c>, or for checks expected to fail in this layout and runtime (<see cref="Check.ExpectedToFail"/>),
    /// <c>[XFAIL]</c> (expected failure, not counted) and <c>[XPASS]</c> (unexpected pass).
    /// </summary>
    public static async Task<Result> RunAsync(HttpClient client, IEnumerable<Check> checks, string phase, TextWriter output)
    {
        var result = new Result(0, 0, 0);
        foreach (var check in checks)
        {
            var expectFailure = check.ExpectedToFail;
            try
            {
                await check.Run(client);
                result = result with { Passed = result.Passed + 1 };
                output.WriteLine($"[{(expectFailure ? "XPASS" : "PASS")}] {phase} | {check.Area} | {check.Name}");
            }
            catch (Exception ex)
            {
                var message = ex is ProbeFailure ? ex.Message : $"{ex.GetType().Name}: {ex.Message}";
                result = expectFailure
                    ? result with { ExpectedFailures = result.ExpectedFailures + 1 }
                    : result with { Failed = result.Failed + 1 };
                output.WriteLine($"[{(expectFailure ? "XFAIL" : "FAIL")}] {phase} | {check.Area} | {check.Name} | {message.ReplaceLineEndings(" ")}");
            }
        }

        return result;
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