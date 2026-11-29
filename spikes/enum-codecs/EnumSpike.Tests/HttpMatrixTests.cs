using System.Net;
using System.Text;
using System.Text.Json;

namespace EnumSpike.Tests;

/// <summary>
/// Executable compatibility matrix for textual binding locations (#141 §7–§8). Records what every
/// strategy accepts; the experimental-mode assertions live in <see cref="SemanticsTests"/>.
/// </summary>
[TestFixture]
public class HttpMatrixTests
{
    public static readonly string[] ShipmentInputs =
    [
        "in-transit", "In-Transit", "IN-TRANSIT", "InTransit", "intransit", "INTRANSIT",
        "delivered", "Delivered", "DELIVERED", "0", "1", "42", "-1", "1.0", " delivered", "delivered ", " Delivered", "Delivered ",
        "InTransit,Delivered", "in transit", "délivered", "",
    ];

    public static readonly string[] NumericInputs = ["1", "2", "10", "0", "3", "Value1", "value10", "01"];
    public static readonly string[] ShadowInputs = ["Active", "ACTIVE", "active", "aCTIVE", "0", "1"];
    public static readonly string[] EmptyInputs = ["", "none", "None", "NONE", "Empty", "empty"];
    public static readonly string[] AccentedInputs =
        ["café", "CAFÉ", "Café", "cafe", "with space", "WithSpace", "quote\"d", "back\\slash", "emoji-😀", "EMOJI-😀", "Emoji", "ΣΊΣΥΦΟΣ", "σίσυφος", "Σίσυφος"];

    private static IEnumerable<string> Strategies()
    {
        yield return "moa";
        if (Mode.Codecs)
        {
            yield return "A";
            yield return "B";
        }
    }

    private static string Prefix(string strategy) => strategy == "moa" ? "" : "/" + strategy;

    private static async Task<string> Send(HttpClient client, HttpRequestMessage request)
    {
        try
        {
            using var response = await client.SendAsync(request);
            var body = await response.Content.ReadAsStringAsync();
            return response.StatusCode == HttpStatusCode.OK ? "200 " + body : ((int)response.StatusCode).ToString();
        }
        catch (Exception e)
        {
            // TestServer surfaces unhandled endpoint exceptions to the client.
            return "EXC " + e.GetType().Name + (e is Microsoft.AspNetCore.Http.BadHttpRequestException b ? "(" + b.StatusCode + ")" : "");
        }
    }

    private static string Field(string outcome, string field)
    {
        if (!outcome.StartsWith("200 ", StringComparison.Ordinal)) return outcome;
        using var doc = JsonDocument.Parse(outcome[4..]);
        return doc.RootElement.TryGetProperty(field, out var value) ? "200 " + value : "200 <absent>";
    }

    [Test]
    public async Task Record_binding_matrix()
    {
        await using var host = await ProbeHost.StartAsync();
        var client = host.Client;
        var matrix = new Matrix();

        foreach (var strategy in Strategies())
        {
            var p = Prefix(strategy);

            foreach (var v in ShipmentInputs)
            {
                if (v.Length > 0)
                    matrix.Add("binding", "path", strategy, v, Field(await Send(client, new(HttpMethod.Get, $"{p}/params/{Uri.EscapeDataString(v)}")), "path"));
                matrix.Add("binding", "query", strategy, v, Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered?q={Uri.EscapeDataString(v)}")), "query"));
                if (v.Length == 0 || !char.IsWhiteSpace(v[0]) && !char.IsWhiteSpace(v[^1]) && v.All(char.IsAscii))
                {
                    var h = new HttpRequestMessage(HttpMethod.Get, $"{p}/params/Delivered");
                    h.Headers.TryAddWithoutValidation("X-State", v);
                    matrix.Add("binding", "header", strategy, v, Field(await Send(client, h), "header"));
                }

                var required = new HttpRequestMessage(HttpMethod.Get, $"{p}/required?qr={Uri.EscapeDataString(v)}");
                required.Headers.TryAddWithoutValidation("X-Required", "Delivered");
                matrix.Add("binding", "query-required", strategy, v, Field(await Send(client, required), "query"));

                var form = new MultipartFormDataContent { { new StringContent(v), "state" } };
                matrix.Add("binding", "form", strategy, v, Field(await Send(client, new(HttpMethod.Post, $"{p}/form") { Content = form }), "path"));
                var optionalForm = new MultipartFormDataContent { { new StringContent("Delivered"), "state" }, { new StringContent(v), "optional" } };
                matrix.Add("binding", "form-optional", strategy, v, Field(await Send(client, new(HttpMethod.Post, $"{p}/form") { Content = optionalForm }), "optional"));
            }

            // Raw (pre-encoded) URL input.
            foreach (var raw in new[] { "in%2Dtransit", "%69n-transit", "in-transit%20", "in+transit" })
            {
                matrix.Add("binding", "path-raw", strategy, raw, Field(await Send(client, new(HttpMethod.Get, $"{p}/params/{raw}")), "path"));
                matrix.Add("binding", "query-raw", strategy, raw, Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered?q={raw}")), "query"));
            }

            foreach (var v in NumericInputs)
                matrix.Add("binding", "query(NumericCode)", strategy, v, Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered?n={Uri.EscapeDataString(v)}")), "numeric"));
            foreach (var v in ShadowInputs)
                matrix.Add("binding", "query(CaseShadow)", strategy, v, Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered?cs={Uri.EscapeDataString(v)}")), "shadow"));
            foreach (var v in EmptyInputs)
                matrix.Add("binding", "query(EmptyValue)", strategy, v, Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered?e={Uri.EscapeDataString(v)}")), "empty"));
            foreach (var v in AccentedInputs)
                matrix.Add("binding", "query(Accented)", strategy, v, Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered?u={Uri.EscapeDataString(v)}")), "accented"));

            // Missing / empty / defaults.
            matrix.Add("binding", "query", strategy, "<missing>", Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered")), "query"));
            matrix.Add("binding", "query", strategy, "<no '='>", Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered?q")), "query"));
            matrix.Add("binding", "query(default: delivered)", strategy, "<missing>", Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered")), "defaulted"));
            var missingRequired = new HttpRequestMessage(HttpMethod.Get, $"{p}/required");
            missingRequired.Headers.TryAddWithoutValidation("X-Required", "Delivered");
            matrix.Add("binding", "query-required", strategy, "<missing>", Field(await Send(client, missingRequired), "query"));
            matrix.Add("binding", "header-required", strategy, "<missing>", Field(await Send(client, new(HttpMethod.Get, $"{p}/required?qr=Delivered")), "header"));
            var noForm = new MultipartFormDataContent { { new StringContent("x"), "label" } };
            matrix.Add("binding", "form", strategy, "<missing>", Field(await Send(client, new(HttpMethod.Post, $"{p}/form") { Content = noForm }), "path"));

            // Collections.
            foreach (var qs in new[] { "qs=in-transit&qs=Delivered", "qs=in-transit,delivered", "qs=bogus&qs=delivered", "qs=1&qs=0", "qs=" })
                matrix.Add("binding", "query-array", strategy, qs, Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered?{qs}")), "queries"));
            foreach (var hs in new[] { new[] { "in-transit", "Delivered" }, new[] { "in-transit,delivered" }, new[] { "bogus" } })
            {
                var h = new HttpRequestMessage(HttpMethod.Get, $"{p}/params/Delivered");
                foreach (var value in hs) h.Headers.TryAddWithoutValidation("X-States", value);
                matrix.Add("binding", "header-array", strategy, string.Join(" | ", hs), Field(await Send(client, h), "headers"));
            }

            foreach (var fs in new[] { new[] { "in-transit", "Delivered" }, new[] { "in-transit,delivered" }, new[] { "bogus" } })
            {
                var form = new MultipartFormDataContent { { new StringContent("Delivered"), "state" } };
                foreach (var value in fs) form.Add(new StringContent(value), "states");
                matrix.Add("binding", "form-array", strategy, string.Join(" | ", fs), Field(await Send(client, new(HttpMethod.Post, $"{p}/form") { Content = form }), "queries"));
            }

            // Cookies are not bound by MOA; a property without a binding attribute binds by its CLR name.
            var cookie = new HttpRequestMessage(HttpMethod.Get, $"{p}/params/Delivered");
            cookie.Headers.TryAddWithoutValidation("Cookie", "session-state=in-transit");
            matrix.Add("binding", "cookie", strategy, "session-state=in-transit", Field(await Send(client, cookie), "cookie"));
            matrix.Add("binding", "cookie", strategy, "?SessionState=Delivered", Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered?SessionState=Delivered")), "cookie"));

            // Validation attributes on [AsParameters] properties.
            matrix.Add("binding", "query(tag minLength 3)", strategy, "ab", Field(await Send(client, new(HttpMethod.Get, $"{p}/params/Delivered?tag=ab")), "label"));
        }

        if (Mode.Codecs)
        {
            foreach (var v in new[] { "in-transit", "InTransit" })
            {
                matrix.Add("binding", "path(C1 extension TryParse)", "C", v, Field(await Send(client, new(HttpMethod.Get, $"/C/extension/{v}")), "path"));
                var c = new HttpRequestMessage(HttpMethod.Get, $"/C/required?qr={v}");
                c.Headers.TryAddWithoutValidation("X-Required", "Delivered");
                matrix.Add("binding", "query-required(C2 BindAsync)", "C", v, Field(await Send(client, c), "query"));
            }

            matrix.Add("binding", "query-required(C2 BindAsync)", "C", "<missing>", Field(await Send(client, new(HttpMethod.Get, "/C/required")), "query"));
        }

        // Top-level JSON bodies (generated mapping only).
        foreach (var json in new[] { "\"in-transit\"", "\"InTransit\"", "\"DELIVERED\"", "1", "\"bogus\"" })
            matrix.Add("binding", "json-body(top-level enum)", "moa", json,
                await Send(client, new(HttpMethod.Post, "/json/body") { Content = new StringContent(json, Encoding.UTF8, "application/json") }));
        matrix.Add("binding", "json-body(top-level enum)", "moa", "?request=Delivered (query)",
            await Send(client, new(HttpMethod.Post, "/json/body?request=Delivered") { Content = new StringContent("\"in-transit\"", Encoding.UTF8, "application/json") }));
        matrix.Add("binding", "json-body(top-level string)", "moa", "\"hello\"",
            Field(await Send(client, new(HttpMethod.Post, "/json/string-body") { Content = new StringContent("\"hello\"", Encoding.UTF8, "application/json") }), "label"));
        matrix.Add("binding", "json-body(top-level string)", "moa", "?request=fromquery (query)",
            Field(await Send(client, new(HttpMethod.Post, "/json/string-body?request=fromquery") { Content = new StringContent("\"hello\"", Encoding.UTF8, "application/json") }), "label"));

        matrix.Write("http");
    }
}
