using System.Net;
using System.Text.Json.Nodes;

using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;

namespace MinimalOpenAPI.EnumIntegrationTests;

/// <summary>
/// Generated enums in route, query, header, cookie and multipart form inputs are bound with their codecs
/// (#141), through binding models in the generated mapping; handlers are unchanged.
/// </summary>
[TestFixture]
public sealed class EnumBindingTests
{
    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartAsync() => _host = await TestHost.StartAsync(configureApp: TestHost.ExceptionCapture);

    [OneTimeTearDown]
    public async Task StopAsync() => await _host.DisposeAsync();

    [TestCase("in-transit", "in-transit")]
    [TestCase("InTransit", "in-transit")]
    [TestCase("IN-TRANSIT", "in-transit")]
    [TestCase("in%2Dtransit", "in-transit")]
    [TestCase("delivered%20", "delivered")]
    public async Task Path_parameters_read_authored_values_and_aliases(string segment, string expected)
        => Assert.That((await GetEchoAsync($"/binding/{segment}"))["path"]!.GetValue<string>(), Is.EqualTo(expected));

    [TestCase("0")]
    [TestCase("1")]
    [TestCase("unknown")]
    [TestCase("Delivered,InTransit")]
    [TestCase("in%20transit")]
    public async Task Invalid_path_parameters_are_bad_requests(string segment)
        => await AssertStatusAsync($"/binding/{segment}", HttpStatusCode.BadRequest);

    [TestCase("q=delivered", "q", "\"delivered\"")]
    [TestCase("q=Delivered", "q", "\"delivered\"")]
    [TestCase("q=DELIVERED", "q", "\"delivered\"")]
    [TestCase("q=+delivered", "q", "\"delivered\"")]
    [TestCase("q=in-transit", "q", "\"in-transit\"")]
    [TestCase("", "q", "null")]
    [TestCase("qs=delivered&qs=InTransit", "qs", """["delivered","in-transit"]""")]
    [TestCase("n=1", "n", "\"1\"")]
    [TestCase("", "n", "\"10\"")]
    [TestCase("n=10", "n", "\"10\"")]
    [TestCase("n=Value2", "n", "\"2\"")]
    [TestCase("e=", "e", "\"\"")]
    [TestCase("e=none", "e", "\"none\"")]
    [TestCase("u=CAF%C3%89", "u", "\"café\"")]
    [TestCase("u=na%C3%AFve", "u", "\"naïve\"")]
    public async Task Query_parameters_read_authored_values_and_aliases(string query, string property, string expected)
    {
        var echo = await GetEchoAsync($"/binding/delivered?{query}");

        Assert.That(JsonNode.DeepEquals(echo[property], JsonNode.Parse(expected)), Is.True, echo.ToJsonString());
    }

    [TestCase("q=0")]
    [TestCase("q=1")]
    [TestCase("q=")]
    [TestCase("q=&q=")]
    [TestCase("q=delivered&q=")]
    [TestCase("q=&q=delivered")]
    [TestCase("q=unknown")]
    [TestCase("q=Delivered,InTransit")]
    [TestCase("qs=delivered&qs=0")]
    [TestCase("qs=delivered&qs=")]
    [TestCase("n=0")]
    [TestCase("n=3")]
    [TestCase("n=")]
    public async Task Invalid_query_parameters_are_bad_requests(string query)
        => await AssertStatusAsync($"/binding/delivered?{query}", HttpStatusCode.BadRequest);

    [TestCase("delivered", "delivered")]
    [TestCase("InTransit", "in-transit")]
    [TestCase(" in-transit ", "in-transit")]
    public async Task Header_parameters_read_authored_values_and_aliases(string header, string expected)
    {
        var echo = await GetEchoAsync("/binding/delivered", request => request.Headers.Add("X-State", header));

        Assert.That(echo["header"]!.GetValue<string>(), Is.EqualTo(expected));
    }

    [TestCase(null, "10")]
    [TestCase("2", "2")]
    public async Task Referenced_header_default_is_used_only_when_the_header_is_missing(string? header, string expected)
    {
        var echo = await GetEchoAsync("/binding/delivered", request =>
        {
            if (header is not null)
                request.Headers.Add("X-Code", header);
        });

        Assert.That(echo["headerCode"]!.GetValue<string>(), Is.EqualTo(expected));
    }

    [TestCase("0")]
    [TestCase("")]
    public async Task Invalid_header_value_does_not_fall_back_to_its_referenced_default(string value)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/binding/delivered");
        request.Headers.Add("X-Code", value);

        using var response = await _host.Client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Header_arrays_read_every_header_value()
    {
        var echo = await GetEchoAsync("/binding/delivered", request =>
        {
            request.Headers.Add("X-States", "delivered");
            request.Headers.Add("X-States", "InTransit");
        });

        Assert.That(echo["headers"]!.ToJsonString(), Is.EqualTo("""["delivered","in-transit"]"""));
    }

    [TestCase("0")]
    [TestCase("unknown")]
    [TestCase("")]
    public async Task Invalid_header_parameters_are_bad_requests(string header)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/binding/delivered");
        request.Headers.Add("X-State", header);

        using var response = await _host.Client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [TestCase("", "")]
    [TestCase("delivered", "")]
    [TestCase("", "delivered")]
    public async Task Repeated_scalar_headers_with_empty_values_are_rejected(string first, string second)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/binding/delivered");
        request.Headers.Add("X-State", [first, second]);
        using var response = await _host.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [TestCase("session-state=delivered", "delivered")]
    [TestCase(null, null)]
    public async Task Cookie_parameters_bind_from_the_authored_cookie_only(string? cookie, string? expected)
    {
        var echo = await GetEchoAsync("/binding/delivered?SessionState=InTransit", request =>
        {
            if (cookie is not null)
                request.Headers.Add("Cookie", cookie);
        });

        Assert.That(echo["cookie"]?.GetValue<string>(), Is.EqualTo(expected));
    }

    [TestCase(null, "10")]
    [TestCase("session-code=2", "2")]
    // ASP.NET Core's cookie parser drops empty cookie values, so an empty cookie is a missing cookie.
    [TestCase("session-code=", "10")]
    public async Task Referenced_cookie_default_is_used_only_when_the_cookie_is_missing(string? cookie, string expected)
    {
        var echo = await GetEchoAsync("/binding/delivered?SessionCode=1", request =>
        {
            if (cookie is not null)
                request.Headers.Add("Cookie", cookie);
        });

        Assert.That(echo["cookieCode"]!.GetValue<string>(), Is.EqualTo(expected));
    }

    [TestCase("session-code=0")]
    [TestCase("session-code=Value3")]
    public async Task Invalid_cookie_value_does_not_fall_back_to_its_referenced_default(string cookie)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/binding/delivered");
        request.Headers.Add("Cookie", cookie);

        using var response = await _host.Client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Invalid_cookie_is_bad_request_even_when_the_query_value_is_valid()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/binding/delivered?SessionState=InTransit");
        request.Headers.Add("Cookie", "session-state=unknown");

        using var response = await _host.Client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [TestCase("visit-count=7", HttpStatusCode.OK)]
    [TestCase("visit-count=bad", HttpStatusCode.BadRequest)]
    [TestCase(null, HttpStatusCode.BadRequest)]
    public async Task Required_scalar_cookie_binds_without_an_enum_binding_model(string? cookie, HttpStatusCode status)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/cookie-count?VisitCount=17");
        if (cookie is not null)
            request.Headers.Add("Cookie", cookie);

        using var response = await _host.Client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(status));
        if (status == HttpStatusCode.OK)
            Assert.That(await response.Content.ReadAsStringAsync(), Is.EqualTo("7"));
    }

    [Test]
    public async Task Scalar_cookie_constraints_are_enforced_by_framework_validation()
    {
        await using var host = await TestHost.StartAsync(configureBuilder: builder => builder.Services.AddValidation());
        using var request = new HttpRequestMessage(HttpMethod.Get, "/cookie-count");
        request.Headers.Add("Cookie", "visit-count=11");

        using var response = await host.Client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [TestCase("desktop", HttpStatusCode.OK)]
    [TestCase("tablet", HttpStatusCode.BadRequest)]
    [TestCase(null, HttpStatusCode.OK)]
    public async Task Mapped_cookie_uses_the_domain_parser(string? device, HttpStatusCode status)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/cookie-device?DeviceId=mobile");
        if (device is not null)
            request.Headers.Add("Cookie", $"device-id={device}");

        using var response = await _host.Client.SendAsync(request);

        Assert.That(response.StatusCode, Is.EqualTo(status));
        if (status == HttpStatusCode.OK)
        {
            var echo = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
            Assert.That(echo["text"]?.GetValue<string>(), Is.EqualTo(device));
        }
    }

    [Test]
    public async Task Other_parameters_of_the_operation_are_bound_as_before()
    {
        var echo = await GetEchoAsync("/binding/delivered?region=UsEast&tag=x");
        Assert.That(echo["text"]!.GetValue<string>(), Is.EqualTo("x"));
        Assert.That(echo["region"]!.GetValue<string>(), Is.EqualTo("UsEast"), "inline enum parameters are strings, as before");

        // A missing defaulted parameter binds like it does in an operation the change does not touch.
        var bound = await GetEchoAsync("/binding/delivered");
        var plain = await GetEchoAsync("/plain/1");
        Assert.That(bound["text"]?.GetValue<string>() ?? "(null)", Is.EqualTo(plain["region"]!.GetValue<string>()));
    }

    [Test]
    public async Task Required_parameters_bind_and_are_required()
    {
        var echo = await GetEchoAsync("/binding-required?qr=Delivered", request => request.Headers.Add("X-Required", "in-transit"));
        Assert.That(echo["q"]!.GetValue<string>(), Is.EqualTo("delivered"));
        Assert.That(echo["header"]!.GetValue<string>(), Is.EqualTo("in-transit"));

        await AssertStatusAsync("/binding-required?qr=delivered", HttpStatusCode.BadRequest);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/binding-required");
        request.Headers.Add("X-Required", "delivered");
        using var response = await _host.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [TestCase("qr=")]
    [TestCase("qr=&qr=delivered")]
    [TestCase("qr=unknown")]
    public async Task Required_nullable_enum_parameters_reject_invalid_values(string query)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/binding-required?{query}");
        request.Headers.Add("X-Required", "delivered");
        using var response = await _host.Client.SendAsync(request);
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Form_fields_read_authored_values_and_aliases()
    {
        var echo = await PostFormAsync("/binding-form",
            ("state", "InTransit"), ("optional", "DELIVERED"), ("states", "delivered"), ("states", "In-Transit"),
            ("label", "text"), ("metadata.kind", "Delivered"), ("metadata.note", "note"));

        Assert.Multiple(() =>
        {
            Assert.That(echo["path"]!.GetValue<string>(), Is.EqualTo("in-transit"));
            Assert.That(echo["optional"]!.GetValue<string>(), Is.EqualTo("delivered"));
            Assert.That(echo["qs"]!.ToJsonString(), Is.EqualTo("""["delivered","in-transit"]"""));
            Assert.That(echo["text"]!.GetValue<string>(), Is.EqualTo("text"));
            Assert.That(echo["kind"]!.GetValue<string>(), Is.EqualTo("delivered"), "nested form records");
            Assert.That(echo["region"]!.GetValue<string>(), Is.EqualTo("note"));
        });
    }

    [Test]
    public async Task Form_files_bind_next_to_enum_fields()
    {
        using var content = new MultipartFormDataContent
        {
            { new StringContent("delivered"), "state" },
            { new ByteArrayContent([1, 2, 3]), "file", "upload.bin" },
        };

        using var response = await _host.Client.PostAsync("/binding-form", content);
        var echo = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.That(echo["file"]!.GetValue<string>(), Is.EqualTo("upload.bin"));
    }

    [Test]
    public async Task Empty_optional_form_fields_have_no_value()
    {
        var echo = await PostFormAsync("/binding-form", ("state", "delivered"), ("optional", ""), ("metadata.kind", ""));

        Assert.That(echo["optional"], Is.Null);
        Assert.That(echo["kind"], Is.Null);
    }

    [TestCase("state", "0")]
    [TestCase("state", "unknown")]
    [TestCase("state", "")]
    [TestCase("optional", "1")]
    [TestCase("states", "0")]
    [TestCase("metadata.kind", "unknown")]
    public async Task Invalid_form_fields_are_bad_requests(string field, string value)
    {
        var fields = field == "state" ? new[] { (field, value) } : [("state", "delivered"), (field, value)];

        using var response = await PostFormRawAsync("/binding-form", fields);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task Missing_required_form_fields_are_reported_by_the_required_field_filter()
    {
        using var response = await PostFormRawAsync("/binding-form", [("label", "text")]);
        var body = await response.Content.ReadAsStringAsync();

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(body, Does.Contain("The state field is required."));
    }

    [Test]
    public async Task A_form_without_fields_binds_an_empty_request()
    {
        // The required-field filter replaces a missing form record with an empty one (now the binding model).
        using var response = await PostFormRawAsync("/binding-optional-form", [("unrelated", "x")]);
        var echo = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That(echo["text"]!.GetValue<string>(), Is.EqualTo("bound"));
        Assert.That(echo["optional"], Is.Null);
    }

    [Test]
    public async Task Operations_without_enum_inputs_are_mapped_as_before()
    {
        Assert.That((await GetEchoAsync("/plain/7?name=x"))["text"]!.GetValue<string>(), Is.EqualTo("7:x"));
        Assert.That((await PostFormAsync("/plain-form", ("label", "y")))["text"]!.GetValue<string>(), Is.EqualTo("y"));
    }

    [Test]
    public async Task Endpoint_filters_observe_the_binding_types_of_operations_with_enum_inputs()
    {
        var key = Guid.NewGuid().ToString();
        await GetEchoAsync("/binding/delivered?q=delivered", request => request.Headers.Add(ObservedArguments.Header, key));

        var arguments = ObservedArguments.ByRequest[key].Split(',');
        Assert.That(arguments, Is.EqualTo(new[] { "EnumParameter`2", "Parameters", nameof(BindParametersEndpoint), "CancellationToken" }));
    }

    [Test]
    public async Task Endpoint_filters_read_the_handler_arguments_with_GetHandlerArgument()
    {
        var bound = Guid.NewGuid().ToString();
        var plain = Guid.NewGuid().ToString();
        await GetEchoAsync("/binding/in-transit?q=Delivered&qs=delivered&qs=in-transit", request => request.Headers.Add(ObservedArguments.Header, bound));
        await GetEchoAsync("/plain/7?name=x", request => request.Headers.Add(ObservedArguments.Header, plain));

        Assert.That(ObservedArguments.HandlerArguments[bound], Is.EqualTo("InTransit:Delivered:Delivered+InTransit"), "projected from the binding types");
        Assert.That(ObservedArguments.HandlerArguments[plain], Is.EqualTo("7:x"), "the arguments themselves");
    }

    [Test]
    public async Task Endpoint_filters_observe_the_handler_types_of_other_operations()
    {
        var key = Guid.NewGuid().ToString();
        await GetEchoAsync("/plain/1", request => request.Headers.Add(ObservedArguments.Header, key));

        Assert.That(ObservedArguments.ByRequest[key].Split(','), Is.EqualTo(new[] { "Int32", "Parameters", nameof(BindPlainEndpoint), "CancellationToken" }));
    }

    [Test]
    public void Endpoint_metadata_describes_the_binding_types_and_keeps_the_response_metadata()
    {
        var endpoints = _host.Services.GetRequiredService<EndpointDataSource>().Endpoints;
        var bound = endpoints.Single(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == "bindParameters");
        var plain = endpoints.Single(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == "bindPlain");

        static IReadOnlyList<string> Describe(Endpoint endpoint)
            => endpoint.Metadata.GetOrderedMetadata<IParameterBindingMetadata>()
                .Select(m => $"{m.Name}:{(Nullable.GetUnderlyingType(m.ParameterInfo.ParameterType) ?? m.ParameterInfo.ParameterType).Name}")
                .ToList();

        TestContext.Out.WriteLine("bindParameters: " + string.Join(", ", Describe(bound)));
        TestContext.Out.WriteLine("bindPlain: " + string.Join(", ", Describe(plain)));
        Assert.Multiple(() =>
        {
            Assert.That(Describe(bound), Does.Contain("state:EnumParameter`2"), "the adapter, not ShipmentState");
            Assert.That(Describe(bound), Does.Contain("q:EnumParameter`2").Or.Contain("Q:EnumParameter`2"));
            Assert.That(Describe(bound).Any(d => d.EndsWith(":ShipmentState", StringComparison.Ordinal)), Is.False);
            Assert.That(Describe(plain), Does.Contain("id:Int32"));
            Assert.That(
                bound.Metadata.GetOrderedMetadata<IProducesResponseTypeMetadata>().Select(m => (m.StatusCode, m.Type?.Name)),
                Does.Contain((200, "BindingEcho")));
        });
    }

    private async Task<JsonNode> GetEchoAsync(string url, Action<HttpRequestMessage>? configure = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        configure?.Invoke(request);
        using var response = await _host.Client.SendAsync(request);
        var body = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        return JsonNode.Parse(body)!;
    }

    private async Task AssertStatusAsync(string url, HttpStatusCode expected)
    {
        using var response = await _host.Client.GetAsync(url);
        Assert.That(response.StatusCode, Is.EqualTo(expected));
    }

    private async Task<JsonNode> PostFormAsync(string url, params (string Name, string Value)[] fields)
    {
        using var response = await PostFormRawAsync(url, fields);
        var body = await response.Content.ReadAsStringAsync();
        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK), body);
        return JsonNode.Parse(body)!;
    }

    private Task<HttpResponseMessage> PostFormRawAsync(string url, IEnumerable<(string Name, string Value)> fields)
    {
        var content = new MultipartFormDataContent();
        foreach (var (name, value) in fields)
            content.Add(new StringContent(value), name);
        return _host.Client.PostAsync(url, content);
    }
}

/// <summary>Invalid enum inputs fail like other binding failures under the host's error handling.</summary>
[TestFixture]
public sealed class EnumBindingErrorHandlingTests
{
    [Test]
    public async Task ThrowOnBadRequest_raises_BadHttpRequestException()
    {
        await using var host = await TestHost.StartAsync(
            configureBuilder: builder => builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true),
            configureApp: TestHost.ExceptionCapture);

        foreach (var url in new[] { "/binding/0", "/binding/delivered?q=1", "/binding-required?qr=x" })
        {
            using var response = await host.Client.GetAsync(url);
            Assert.That((int)response.StatusCode, Is.EqualTo(599), url);
            Assert.That(response.Headers.GetValues(TestHost.ExceptionHeader).Single(), Is.EqualTo(nameof(BadHttpRequestException)), url);
        }
    }

    [TestCase("q=")]
    [TestCase("q=&q=")]
    public async Task ThrowOnBadRequest_raises_BadHttpRequestException_for_an_explicit_empty_enum(string query)
    {
        await using var host = await TestHost.StartAsync(
            configureBuilder: builder => builder.Services.Configure<RouteHandlerOptions>(options => options.ThrowOnBadRequest = true),
            configureApp: TestHost.ExceptionCapture);

        using var response = await host.Client.GetAsync($"/binding/delivered?{query}");
        Assert.That((int)response.StatusCode, Is.EqualTo(599));
        Assert.That(response.Headers.GetValues(TestHost.ExceptionHeader).Single(), Is.EqualTo(nameof(BadHttpRequestException)));
    }

    [Test]
    public async Task Problem_details_and_the_exception_handler_answer_400_not_500()
    {
        await using var host = await TestHost.StartAsync(
            configureBuilder: builder => builder.Services.AddProblemDetails(),
            configureApp: app =>
            {
                app.UseExceptionHandler();
                app.UseStatusCodePages();
            });

        foreach (var url in new[] { "/binding/0", "/binding/delivered?q=1" })
        {
            using var response = await host.Client.GetAsync(url);
            Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest), url);
            Assert.That(response.Content.Headers.ContentType?.MediaType, Is.EqualTo("application/problem+json"), url);
        }
    }
}