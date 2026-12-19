using System.Reflection;
using System.Text;

namespace MinimalOpenAPI.ValidationTests;

/// <summary>
/// ASP.NET Core validation (<c>AddValidation()</c>) of generated endpoints (#151): constraints of JSON bodies, grouped
/// parameters (plain and enum-bound), projected enum parameters and multipart bodies are enforced on every target
/// framework, like equivalent handwritten endpoints, and invalid requests never reach a handler.
/// </summary>
/// <remarks>
/// The validation generator only sees generated endpoints with two-phase generation: with
/// <c>MinimalOpenApiPreCompilation=false</c> generated endpoints are not validated, and handwritten ones still are.
/// </remarks>
public sealed class ValidationTests
{
#if MOA_SINGLE_PHASE
    private static readonly bool GeneratedEndpointsValidated = false;
#else
    private static readonly bool GeneratedEndpointsValidated = true;
#endif

    // On .NET 11 and later, with two-phase generation, every endpoint-generating project registers its own validation
    // through AddMinimalOpenApi() (#168): a host without an explicit AddValidation() call is validated too, for its
    // generated and handwritten endpoints, and so is a class library that maps endpoints. The registration is
    // assembly-local: MinimalOpenApiValidationRegistration=false in the host omits the host's only (the library's
    // still validates the library's endpoints), and in the library the library's only.
#if NET11_0_OR_GREATER && !MOA_SINGLE_PHASE && !MOA_HOST_REGISTRATION_OFF
    private static readonly bool AutomaticRegistration = true;
#else
    private static readonly bool AutomaticRegistration = false;
#endif
#if NET11_0_OR_GREATER && !MOA_SINGLE_PHASE && !MOA_LIBRARY_REGISTRATION_OFF
    private static readonly bool LibraryAutomaticRegistration = true;
#else
    private static readonly bool LibraryAutomaticRegistration = false;
#endif

    private const string ValidUpload = "title=abc&count=3&status=in-progress&scores=1&tags=x&@document=d.bin&@attachments=a.bin&details.name=n";
    private const string InvalidUpload = "title=ab&count=30&scores=1&scores=2&scores=3&tags=x&tags=y&tags=z&@document=d.bin&@attachments=a.bin&@attachments=b.bin&details.name=toolong";
    private const string Guid = "3f2504e0-4f89-11d3-9a0c-0305e82c3301";

    private TestHost _validated = null!;
    private TestHost _unvalidated = null!;

    [OneTimeSetUp]
    public async Task StartAsync()
    {
        _validated = await TestHost.StartAsync(validation: true);
        _unvalidated = await TestHost.StartAsync(validation: false);
    }

    [OneTimeTearDown]
    public async Task StopAsync()
    {
        await _validated.DisposeAsync();
        await _unvalidated.DisposeAsync();
    }

    public static IEnumerable<TestCaseData> ValidRequests()
    {
        yield return new TestCaseData(Request.PostJson("/items", """{"name":"widget","quantity":5,"tags":["a"]}"""), "200 name=widget;quantity=5;tags=[a]").SetName("JSON body");
        yield return new TestCaseData(Request.Get("/search?term=abc&limit=5", "trace"), "200 term=abc;limit=5;trace=trace").SetName("Grouped parameters");
        yield return new TestCaseData(Request.Get("/referenced-parameters?session-id=query"), "200 limit=12;trace=trace;cookie=token;numbers=0").SetName("Omitted referenced parameters use defaults");
        yield return new TestCaseData(Request.Get("/referenced-parameters?limit=7&numbers=1&numbers=2", "valid", "session-id=other"), "200 limit=7;trace=valid;cookie=other;numbers=2").SetName("Supplied referenced parameters override defaults");
        yield return new TestCaseData(Request.Get("/filter?status=in-progress&term=abc&limit=5", "trace"), "200 status=InProgress;term=abc;limit=5;trace=trace").SetName("Enum-bound grouped parameters");
        yield return new TestCaseData(Request.Get("/states/in-progress?term=abc"), "200 status=InProgress;term=abc").SetName("Projected enum path parameter");
        yield return new TestCaseData(Request.Get("/codes/ab"), "200 code=ab").SetName("Path constraints leave route matching and binding unchanged");
        yield return new TestCaseData(Request.PostForm("/uploads", ValidUpload), "200 title=abc;count=3;status=InProgress;scores=[1];tags=[x];document=d.bin;attachments=[a.bin];details=n;states=null").SetName("Multipart body");
        // 64-bit bounds, a pattern matching part of the value and a length constraint on a uuid.
        yield return new TestCaseData(Request.PostForm("/constraints", $"big=3000000000&exact=9007199254740993&level=10&code=abc&id={Guid}&numbers=1&numbers=2"), $"200 big=3000000000;code=abc;id={Guid};numbers=[1,2]").SetName("Multipart constraints");
        yield return new TestCaseData(Request.PostForm("/profiles", "profile.name=Ann&profile.age=30"), "200 profile=Ann/30").SetName("Mapped multipart component");
        yield return new TestCaseData(Request.PostForm("/orders", "reference=abc&lines[0].name=Ann"), "200 reference=abc;lines=[Ann]").SetName("Multipart body bound by the complex form mapper");
        yield return new TestCaseData(Request.PostForm("/badges", "note=abc&badge.label=gold"), "200 note=abc;badge=gold").SetName("Mapped multipart component bound by the complex form mapper");
        yield return new TestCaseData(Request.PostJson("/constrained", $$"""{"big":3000000000,"exact":9007199254740994,"level":"10","code":"abc","id":"{{Guid}}","numbers":[1,2]}"""), $"200 big=3000000000;code=abc;id={Guid};numbers=[1,2]").SetName("JSON constraints");
        yield return new TestCaseData(Request.PostJson("/const/items?mode=fast", """{"kind":"item","flag":true,"version":3,"ratio":0.1}"""), "200 mode=fast;kind=item;flag=True;version=3;ratio=0.1").SetName("JSON and query const");
        yield return new TestCaseData(Request.PostJson("/const/items", """{"kind":"item","flag":true}"""), "200 mode=null;kind=item;flag=True;version=null;ratio=null").SetName("Omitted optional const members are not defaulted");
        yield return new TestCaseData(Request.PostForm("/const/uploads", "kind=item&level=2"), "200 kind=item;level=2").SetName("Multipart const");
        yield return new TestCaseData(Request.PostForm("/const/uploads", "kind=item"), "200 kind=item;level=null").SetName("Multipart omitted optional const");
    }

    public static IEnumerable<TestCaseData> InvalidRequests()
    {
        yield return new TestCaseData(Request.PostJson("/items", """{"name":"ab","quantity":500,"tags":["a","b","c"]}"""), "CreateItemEndpoint", "400 errors:Name,Quantity,Tags").SetName("JSON body");
        yield return new TestCaseData(Request.Get("/search?term=ab&limit=99", "too-long"), "SearchEndpoint", "400 errors:Limit,Term,XTrace").SetName("Grouped parameters");
        yield return new TestCaseData(Request.Get("/referenced-parameters?limit=99&numbers=1&numbers=2&numbers=3", "too-long", "session-id=ab"),
            "ReadReferencedParametersEndpoint", "400 errors:Limit,Numbers,SessionId.Value,XTrace").SetName("Referenced query, header and cookie constraints");
        yield return new TestCaseData(Request.Get("/filter?status=in-progress&term=ab&limit=99", "too-long"), "FilterEndpoint", "400 errors:Limit,Term,XTrace").SetName("Enum-bound grouped parameters");
        yield return new TestCaseData(Request.Get("/states/in-progress?term=ab"), "GetByStatusEndpoint", "400 errors:Term").SetName("Projected enum path parameter");
        yield return new TestCaseData(Request.PostForm("/uploads", InvalidUpload), "UploadEndpoint", "400 errors:Attachments,Count,Details_Name,Scores,Tags,Title").SetName("Multipart body");
        yield return new TestCaseData(Request.PostForm("/constraints", "big=-1&code=xyz&numbers=1&numbers=2&numbers=3"), "SubmitConstraintsEndpoint", "400 errors:Big,Code,Numbers").SetName("Multipart constraints");
        // The constructed value is validated with the mapped type's annotations (StringLength(5), Range(0, 150)).
        yield return new TestCaseData(Request.PostForm("/profiles", "profile.name=toolong&profile.age=200"), "SubmitProfileEndpoint", "400 errors:Profile.Age,Profile.Name").SetName("Mapped multipart component");
        yield return new TestCaseData(Request.PostForm("/orders?reference-code=toolong", "reference=toolong&lines[0].name=Ann"),
            "SubmitOrderEndpoint", "400 errors:Reference,ReferenceCode").SetName("Complex multipart body and grouped query parameters");
        yield return new TestCaseData(Request.PostForm("/badges", "note=toolong&badge.label=toolong"),
            "SubmitBadgeEndpoint", "400 errors:Badge.Label,Note").SetName("Mapped multipart component bound by the complex form mapper");
        yield return new TestCaseData(Request.PostJson("/constrained", """{"big":-1,"code":"xyz","numbers":[1,2,3]}"""), "CreateConstrainedEndpoint", "400 errors:Big,Code,Numbers").SetName("JSON constraints");
        yield return new TestCaseData(Request.PostForm("/constraints", "exact=9007199254740992&empty=0"), "SubmitConstraintsEndpoint", "400 errors:Empty,Exact").SetName("Multipart exact integer boundaries");
        yield return new TestCaseData(Request.PostJson("/constrained", """{"exact":9007199254740995,"empty":1}"""), "CreateConstrainedEndpoint", "400 errors:Empty,Exact").SetName("JSON exact integer boundaries");
        yield return new TestCaseData(Request.PostJson("/const/items?mode=slow", """{"kind":"other","flag":false,"version":4,"ratio":0.2}"""), "CreateConstItemEndpoint", "400 errors:Flag,Kind,Mode,Ratio,Version").SetName("JSON and query const");
        yield return new TestCaseData(Request.PostForm("/const/uploads", "kind=other&level=3"), "UploadConstEndpoint", "400 errors:Kind,Level").SetName("Multipart const");
    }

    [TestCaseSource(nameof(ValidRequests))]
    public async Task Valid_requests_reach_the_handler_with_the_bound_values(Request request, string expected)
    {
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SendAsync(_validated, request), Is.EqualTo(expected), "with AddValidation()");
            Assert.That(await SendAsync(_unvalidated, request), Is.EqualTo(expected), "without AddValidation()");
        });
    }

    [TestCaseSource(nameof(InvalidRequests))]
    public async Task Invalid_requests_are_rejected_before_the_handler(Request request, string handler, string expected)
    {
        var calls = HandlerCalls.Count(handler);
        var actual = await SendAsync(_validated, request);

        if (GeneratedEndpointsValidated)
        {
            Assert.Multiple(() =>
            {
                Assert.That(actual, Is.EqualTo(expected));
                Assert.That(HandlerCalls.Count(handler), Is.EqualTo(calls), "the handler must not run");
            });
        }
        else
        {
            Assert.That(actual, Does.StartWith("200 "), "the legacy generation path is not validated");
        }
    }

    [TestCaseSource(nameof(InvalidRequests))]
    public async Task Without_AddValidation_constraints_are_enforced_only_by_automatic_registration(Request request, string handler, string expected)
    {
        var calls = HandlerCalls.Count(handler);

        if (AutomaticRegistration)
        {
            Assert.That(await SendAsync(_unvalidated, request), Is.EqualTo(expected), "registered by AddMinimalOpenApi() on .NET 11");
            Assert.That(HandlerCalls.Count(handler), Is.EqualTo(calls), "the handler must not run");
        }
        else
        {
            Assert.That(await SendAsync(_unvalidated, request), Does.StartWith("200 "));
            Assert.That(HandlerCalls.Count(handler), Is.EqualTo(calls + 1));
        }
    }

    [TestCase("/items", "/handwritten/items", """{"name":"ab","quantity":500,"tags":["a","b","c"]}""", null, null)]
    [TestCase("/search?term=ab&limit=99", "/handwritten/search?term=ab&limit=99", null, null, "too-long")]
    [TestCase("/filter?status=active&term=ab&limit=99", "/handwritten/search?term=ab&limit=99", null, null, "too-long")]
    [TestCase("/uploads", "/handwritten/uploads", null, "title=ab&count=30&scores=1&scores=2&scores=3&@document=d.bin&details.name=toolong", null)]
    public async Task Generated_endpoints_are_validated_like_handwritten_ones(string generated, string handwritten, string? json, string? form, string? trace)
    {
        if (!GeneratedEndpointsValidated)
            Assert.Ignore("The legacy generation path is not validated.");

        var expected = await SendAsync(_validated, Request.Create(handwritten, json, form, trace));
        Assert.That(expected, Does.StartWith("400 errors:"));
        Assert.That(await SendAsync(_validated, Request.Create(generated, json, form, trace)), Is.EqualTo(expected));
    }

    [Test]
    public async Task Binding_failures_and_missing_required_fields_are_still_rejected()
    {
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SendAsync(_validated, Request.Get("/filter?status=bogus&term=abc")), Is.EqualTo("400"), "an unknown enum value fails binding");
            Assert.That(await SendAsync(_validated, Request.PostForm("/uploads", "title=ab&@document=d.bin")), Is.EqualTo(GeneratedEndpointsValidated ? "400 errors:Title" : "200 title=ab;count=null;status=null;scores=null;tags=null;document=d.bin;attachments=[];details=null;states=null"));
            Assert.That(await SendAsync(_validated, Request.PostForm("/uploads", "title=abc")), Is.EqualTo("400 errors:document"), "missing required fields are reported as before");
        });
    }

    [Test]
    public async Task Incomplete_and_invalid_multipart_requests_are_rejected_with_or_without_validation()
    {
        // The required-field check is an endpoint filter. With AddValidation(), ASP.NET Core validation runs first and
        // may report its errors before the missing fields, as it does for the equivalent handwritten endpoint; exact
        // precedence is not guaranteed, only that the request is rejected with a contract-compatible problem.
        var calls = HandlerCalls.Count("UploadEndpoint");
        var incompleteAndInvalid = Request.PostForm("/uploads", "title=ab&count=30&details.name=toolong");

        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SendAsync(_validated, incompleteAndInvalid),
                Is.EqualTo(GeneratedEndpointsValidated ? "400 errors:Count,Details_Name,Title" : "400 errors:document"), "with AddValidation()");
            Assert.That(await SendAsync(_unvalidated, incompleteAndInvalid),
                Is.EqualTo(AutomaticRegistration ? "400 errors:Count,Details_Name,Title" : "400 errors:document"), "without AddValidation()");
            Assert.That(await SendAsync(_validated, Request.PostForm("/uploads", "title=abc")), Is.EqualTo("400 errors:document"), "once valid, the missing fields are reported");
            Assert.That(HandlerCalls.Count("UploadEndpoint"), Is.EqualTo(calls), "the handler must not run");
        });

        if (GeneratedEndpointsValidated)
        {
            Assert.That(await SendAsync(_validated, Request.PostForm("/uploads", "title=ab")),
                Is.EqualTo(await SendAsync(_validated, Request.PostForm("/handwritten/uploads", "title=ab"))), "ordered like a handwritten endpoint");
        }
    }

    [Test]
    public async Task Omitted_optional_arrays_are_validated_as_the_values_received_by_the_handler()
    {
        var request = Request.PostForm("/uploads", "title=abc&@document=d.bin");
        const string Expected = "200 title=abc;count=null;status=null;scores=null;tags=null;document=d.bin;attachments=[];details=null;states=null";

        Assert.That(await SendAsync(_validated, request), Is.EqualTo(Expected));
        Assert.That(await SendAsync(_unvalidated, request), Is.EqualTo(Expected));
    }

    [TestCase("states=active&states=in-progress", "states=[Active,InProgress]")]
    [TestCase("states=active&states=in-progress&states=active", "400 errors:States")]
    public async Task Optional_enum_arrays_are_validated_when_present(string form, string expected)
    {
        var result = await SendAsync(_validated, Request.PostForm("/uploads", "title=abc&@document=d.bin&" + form));
        if (expected.StartsWith("400", StringComparison.Ordinal) && GeneratedEndpointsValidated)
            Assert.That(result, Is.EqualTo(expected));
        else
            Assert.That(result, Does.StartWith("200 ").And.Contains(expected.StartsWith("400", StringComparison.Ordinal) ? "states=[Active,InProgress,Active]" : expected));
    }

    // An application filter runs before the required-field check, and after ASP.NET Core validation, as it does for
    // an equivalent handwritten endpoint with a required-field filter.
    [TestCase(false, "title=abc", "401")]
    [TestCase(false, "title=ab", "401")]
    [TestCase(true, "title=abc", "401")]
    [TestCase(true, "title=ab", "400 errors:Title")]
    public async Task Consumer_filters_are_ordered_like_handwritten_endpoints(bool validation, string form, string expected)
    {
        // Without an explicit call, .NET 11 validates through the generated registration (the host's handwritten
        // endpoints included), exactly as with the call.
        if (!validation && AutomaticRegistration && form == "title=ab")
            expected = "400 errors:Title";
        await using var host = await TestHost.StartAsync(validation, consumerFilter: true);
        var calls = HandlerCalls.Count("UploadEndpoint");

        var handwritten = await SendAsync(host, Request.PostForm("/handwritten/uploads", form));
        var generated = await SendAsync(host, Request.PostForm("/uploads", form));

        Assert.Multiple(() =>
        {
            Assert.That(handwritten, Is.EqualTo(expected), "handwritten endpoint");
            if (validation && !GeneratedEndpointsValidated)
                Assert.That(generated, Is.EqualTo("401"), "the legacy generation path is not validated");
            else
                Assert.That(generated, Is.EqualTo(handwritten), "generated endpoint");
            Assert.That(HandlerCalls.Count("UploadEndpoint"), Is.EqualTo(calls));
        });
    }

    [TestCase(true)]
    [TestCase(false)]
    public void Multipart_mapping_remains_intercepted(bool validation)
    {
        var host = validation ? _validated : _unvalidated;
        var endpoint = host.App.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>().Single(static endpoint => endpoint.RoutePattern.RawText == "/uploads");

        // Only the antiforgery rejection wraps the framework's delegate; the required-field check is an endpoint filter.
        Delegate inner = endpoint.RequestDelegate!;
        var wrappers = 0;
        while (inner.Target?.GetType().GetField("inner", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) is { } field)
        {
            inner = (Delegate)field.GetValue(inner.Target)!;
            wrappers++;
        }
#if MOA_RDG && !MOA_SINGLE_PHASE
        const bool ExpectedInterception = true;
#else
        const bool ExpectedInterception = false;
#endif
        Assert.That(wrappers, Is.EqualTo(1));
        Assert.That(inner.Method.DeclaringType?.FullName?.StartsWith("Microsoft.AspNetCore.Http.Generated.", StringComparison.Ordinal),
            Is.EqualTo(ExpectedInterception));
    }

    [TestCase("/library/items", """{"name":"ab"}""", "200 name=ab", "400 errors:Name")]
    [TestCase("/library/filter?status=active&term=ab", null, "200 status=Active;term=ab", "400 errors:Term")]
    [TestCase("/library/handwritten/items", """{"name":"ab"}""", "200 name=ab", "400 errors:Name")]
    public async Task Endpoints_mapped_in_a_class_library_are_validated_only_by_its_own_registration(
        string url, string? json, string unregistered, string registered)
    {
        // ASP.NET Core's validation generator only discovers endpoints mapped in the compilation that calls
        // AddValidation(); a class library that maps endpoints is outside the host's, for handwritten endpoints too.
        // This library has no explicit call: on .NET 10 it is not validated; on .NET 11 its generated registration,
        // run by AddMinimalOpenApi(), validates the endpoints it maps, the handwritten one included, whatever the host
        // sets, unless the library itself opts out.
        var expected = LibraryAutomaticRegistration ? registered : unregistered;
        await Assert.MultipleAsync(async () =>
        {
            Assert.That(await SendAsync(_validated, Request.Create(url, json, form: null, trace: null)), Is.EqualTo(expected), "host calls AddValidation()");
            Assert.That(await SendAsync(_unvalidated, Request.Create(url, json, form: null, trace: null)), Is.EqualTo(expected), "host does not");
        });
    }

    private static async Task<string> SendAsync(TestHost host, Request request)
    {
        using var message = request.ToMessage();
        using var response = await host.Client.SendAsync(message);
        return await Form.DescribeAsync(response);
    }

    /// <summary>A request to send to every host.</summary>
    public sealed record Request(string Url, string? Json, string? FormData, string? Trace)
    {
        private string? Cookie { get; init; }

        public static Request Get(string url, string? trace = null, string? cookie = null) => new(url, null, null, trace) { Cookie = cookie };

        public static Request PostJson(string url, string json) => new(url, json, null, null);

        public static Request PostForm(string url, string form) => new(url, null, form, null);

        public static Request Create(string url, string? json, string? form, string? trace) => new(url, json, form, trace);

        public HttpRequestMessage ToMessage()
        {
            var message = new HttpRequestMessage(Json is null && FormData is null ? HttpMethod.Get : HttpMethod.Post, Url);
            if (Json is not null)
                message.Content = new StringContent(Json, Encoding.UTF8, "application/json");
            if (FormData is not null)
                message.Content = global::MinimalOpenAPI.ValidationTests.Form.Parse(FormData);
            if (Trace is not null)
                message.Headers.Add("X-Trace", Trace);
            if (Cookie is not null)
                message.Headers.Add("Cookie", Cookie);
            return message;
        }

        public override string ToString() => Url;
    }
}