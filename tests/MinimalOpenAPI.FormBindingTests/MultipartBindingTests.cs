using Microsoft.AspNetCore.Mvc;

namespace MinimalOpenAPI.FormBindingTests;

/// <summary>
/// Multipart requests are bound field by field by the framework (#128) and reconstructed into the unchanged
/// handler-facing request records. Rejected requests never reach the handler.
/// </summary>
[TestFixture]
[NonParallelizable]
public sealed class MultipartBindingTests
{
    private TestHost _host = null!;

    [OneTimeSetUp]
    public async Task StartAsync() => _host = await TestHost.StartAsync();

    [OneTimeTearDown]
    public async Task StopAsync() => await _host.DisposeAsync();

    private const string None = "display-name=null;count=3;ratio=null;enabled=null;day=null;id=null;state=null;tags=null;scores=null;states=null;document='d.bin';attachments=[];details=n/null/null;extra=null";

    [TestCase("to.street=Main&to.city=Oslo&copies[0].street=A&copies[0].city=B&state=in-transit",
        "200 to=Main/Oslo;copies=['A/B'];state=InTransit;numbers=null")]
    [TestCase("to.street=Main&to.city=Oslo", "200 to=Main/Oslo;copies=null;state=;numbers=null")]
    [TestCase("copies[0].street=A&copies[0].city=B", "400 errors:to")]
    // A mapped object is present only when one of its members binds, not when any key carries its prefix.
    [TestCase("to.unknown=x&state=in-transit", "400 errors:to")]
    // A collection mapped to an existing CLR type is bound by the complex form mapper too.
    [TestCase("to.street=Main&to.city=Oslo&numbers[0]=1&numbers[1]=2", "200 to=Main/Oslo;copies=null;state=;numbers=['1','2']")]
    public async Task Mapped_objects_and_object_arrays_preserve_complex_form_binding(string form, string expected)
        => Assert.That(await PostAsync("/forms/mapped", form), Is.EqualTo(expected));

    // Mapped components without arrays of objects are bound field by field and constructed (#128): a positional record
    // through its constructor, a class through its setters (only for posted fields, so initializers keep their values),
    // a List<int> subclass through Add, and mapped objects nested in mapped objects and in generated records.
    [TestCase("to.street=Main&to.city=Oslo",
        "200 to=Main/Oslo;contact=null;numbers=null;details.contact=null")]
    [TestCase("to.street=Main&to.city=Oslo&contact.name=Ann&numbers=1&numbers=2",
        "200 to=Main/Oslo;contact=Ann/SE/-1/null/null/null;numbers=['1','2'];details.contact=null")]
    [TestCase("to.street=Main&to.city=Oslo&contact.country=NO&contact.age=7&contact.state=delivered&contact.tags=a&contact.tags=b&contact.home.city=Bergen",
        "200 to=Main/Oslo;contact=null/NO/7/Delivered/['a','b']/|Bergen;numbers=null;details.contact=null")]
    [TestCase("to.city=Oslo&details.contact.name=Bo",
        "200 to=/Oslo;contact=null;numbers=null;details.contact=Bo/SE/-1/null/null/null")]
    // An empty value is a value of a string member.
    [TestCase("to.street=&contact.country=",
        "200 to=/;contact=null//-1/null/null/null;numbers=null;details.contact=null")]
    // A mapped object is present only when one of its fields is posted, not when any key carries its prefix.
    [TestCase("to.unknown=x", "400 errors:to")]
    // Values are parsed by the framework's binder and the generated checks, as for generated records.
    [TestCase("to.city=Oslo&contact.age=x", "400")]
    [TestCase("to.city=Oslo&contact.age=", "400 errors:contact.age")]
    [TestCase("to.city=Oslo&contact.age=1&contact.age=2", "400 errors:contact.age")]
    [TestCase("to.city=Oslo&contact.state=lost", "400")]
    [TestCase("to.city=Oslo&numbers=1&numbers=x", "400")]
    [TestCase("to.city=Oslo&numbers=", "400 errors:numbers")]
    public async Task Mapped_objects_and_collections_are_constructed_field_by_field(string form, string expected)
        => Assert.That(await PostAsync("/forms/constructed", form), Is.EqualTo(expected));

    [Test]
    public async Task Mapped_objects_are_constructed_once_per_request_and_path()
    {
        var before = Volatile.Read(ref ContactCard.Constructed);

        Assert.That(await PostAsync("/forms/constructed", "to.city=Oslo&contact.name=A&details.contact.name=B"),
            Does.StartWith("200"));
        Assert.That(Volatile.Read(ref ContactCard.Constructed) - before, Is.EqualTo(2));
    }

    // A mapped type implementing IMinimalOpenApiFactory is created by it from the generated input, once the form
    // contains every property its schema requires; the factory owns the defaults of absent values.
    [TestCase("place.name=Ann", "200 place=Ann/Stockholm/0/null;tally=null")]
    [TestCase("place.name=Ann&place.city=Oslo&place.visits=3&place.state=delivered&tally=1&tally=2", "200 place=Ann/Oslo/3/Delivered;tally=3")]
    [TestCase("place.name=Ann&tally=", "400 errors:tally")]
    [TestCase("place.name=Ann&place.visits=x", "400")]
    [TestCase("tally=1", "400 errors:place")]
    public async Task Mapped_types_with_a_factory_are_created_by_it(string form, string expected)
        => Assert.That(await PostAsync("/forms/factory", form), Is.EqualTo(expected));

    [Test]
    public async Task A_factory_is_not_called_without_the_required_properties_of_its_input()
    {
        var before = Volatile.Read(ref Place.Created);

        Assert.That(await PostAsync("/forms/factory", "place.city=Oslo"), Is.EqualTo("400 errors:place.name"));
        Assert.That(Volatile.Read(ref Place.Created), Is.EqualTo(before));
    }

    [Test]
    public async Task A_factory_is_called_once_per_request_also_when_a_route_group_filter_reads_the_argument()
    {
        string? seen = null;
        // The route group of the generated endpoints reads the handler argument.
        await using var host = await TestHost.StartAsync(configureEndpoints: group => group.AddEndpointFilter(async (context, next) =>
            {
                for (var i = 0; i < context.Arguments.Count; i++)
                {
                    if (context.Arguments[i] is IHandlerArgument<Multipart.Endpoints.SubmitFactoryEndpointBase.Request>)
                        seen = context.GetHandlerArgument<Multipart.Endpoints.SubmitFactoryEndpointBase.Request>(i).Place.ToString();
                }
                return await next(context);
            }));
        var before = Volatile.Read(ref Place.Created);

        using var content = Form.Parse("place.name=Bo");
        var described = await Form.DescribeAsync(await host.Client.PostAsync("/forms/factory", content));

        Assert.Multiple(() =>
        {
            Assert.That(described, Is.EqualTo("200 place=Bo/Stockholm/0/null;tally=null"));
            Assert.That(seen, Is.EqualTo("Bo/Stockholm/0/null"), "the route-group filter ran before MinimalOpenAPI's filter");
            Assert.That(Volatile.Read(ref Place.Created) - before, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task A_factory_is_not_called_without_its_required_properties_when_a_route_group_filter_reads_the_argument()
    {
        string? seen = null;
        await using var host = await TestHost.StartAsync(configureEndpoints: group => group.AddEndpointFilter(async (context, next) =>
            {
                for (var i = 0; i < context.Arguments.Count; i++)
                {
                    if (context.Arguments[i] is IHandlerArgument<Multipart.Endpoints.SubmitFactoryEndpointBase.Request>)
                        seen = context.GetHandlerArgument<Multipart.Endpoints.SubmitFactoryEndpointBase.Request>(i).Place?.ToString() ?? "null";
                }
                return await next(context);
            }));
        var before = Volatile.Read(ref Place.Created);

        using var content = Form.Parse("place.city=Oslo");
        var described = await Form.DescribeAsync(await host.Client.PostAsync("/forms/factory", content));

        Assert.Multiple(() =>
        {
            Assert.That(described, Is.EqualTo("400 errors:place.name"));
            Assert.That(seen, Is.EqualTo("null"), "the route-group filter ran first and saw no value");
            Assert.That(Volatile.Read(ref Place.Created), Is.EqualTo(before), "the factory was not called");
        });
    }

    // A route-group filter reading the argument runs before MinimalOpenAPI's required-field filter: the construction
    // guard rejects every value that filter rejects (an empty or repeated scalar, a present but incomplete nested
    // component, even an optional one), so the factory is never called with it. A wholly absent optional component
    // is valid.
    [TestCase("visit.id=7", "200 visit=7/null/null", 1)]
    [TestCase("visit.id=7&visit.venue.street=Main&visit.venue.zip=123", "200 visit=7/Main/123", 1)]
    [TestCase("visit.id=", "400 errors:visit.id", 0)]
    [TestCase("visit.id=7&visit.id=8", "400 errors:visit.id", 0)]
    [TestCase("visit.id=7&visit.venue.zip=123", "400 errors:visit.venue.street", 0)]
    [TestCase("visit.id=7&visit.venue.street=Main&visit.venue.zip=", "400 errors:visit.venue.zip", 0)]
    public async Task A_factory_is_not_called_with_a_value_the_required_field_filter_rejects(string form, string expected, int calls)
    {
        string? seen = null;
        await using var host = await TestHost.StartAsync(configureEndpoints: group => group.AddEndpointFilter(async (context, next) =>
            {
                for (var i = 0; i < context.Arguments.Count; i++)
                {
                    if (context.Arguments[i] is IHandlerArgument<Multipart.Endpoints.SubmitVisitEndpointBase.Request>)
                        seen = context.GetHandlerArgument<Multipart.Endpoints.SubmitVisitEndpointBase.Request>(i).Visit?.ToString() ?? "null";
                }
                return await next(context);
            }));
        var before = Volatile.Read(ref VisitCard.Created);

        using var content = Form.Parse(form);
        var described = await Form.DescribeAsync(await host.Client.PostAsync("/forms/visits", content));

        Assert.Multiple(() =>
        {
            Assert.That(described, Is.EqualTo(expected));
            Assert.That(seen, calls == 0 ? Is.EqualTo("null") : Is.Not.EqualTo("null"), "the route-group filter read the argument first");
            Assert.That(Volatile.Read(ref VisitCard.Created) - before, Is.EqualTo(calls), "factory calls");
        });
    }

    // The required properties of a mapped type's schema are enforced as wire fields when the form contains the
    // component, independently of the type's own validation, and the type is not constructed without them.
    [TestCase("note=x", "200 member=null")]
    [TestCase("member.id=1&member.home.city=Oslo", "200 member=1/null/Oslo")]
    [TestCase("member.nickname=Bo", "400 errors:member.home,member.id")]
    [TestCase("member.id=1", "400 errors:member.home")]
    [TestCase("member.home.city=Oslo&member.nickname=Bo", "400 errors:member.id")]
    [TestCase("member.id=&member.home.city=Oslo", "400 errors:member.id")]
    public async Task Required_properties_of_a_mapped_type_are_enforced(string form, string expected)
    {
        var before = Volatile.Read(ref MemberCard.Constructed);
        var described = await PostAsync("/forms/members", form);
        Assert.Multiple(() =>
        {
            Assert.That(described, Is.EqualTo(expected));
            if (!expected.StartsWith("200", StringComparison.Ordinal))
                Assert.That(Volatile.Read(ref MemberCard.Constructed), Is.EqualTo(before), "not constructed without its required fields");
        });
    }

    // A mapped type whose optional schema field is an init-only property keeps the framework's complex form mapper:
    // assigning it unconditionally would replace its initial value when the field is absent.
    [TestCase("badge.label=Gold", "200 badge=Gold")]
    [TestCase("badge.unknown=x", "400 errors:badge")]
    public async Task Mapped_types_that_cannot_be_constructed_keep_complex_form_binding(string form, string expected)
        => Assert.That(await PostAsync("/forms/fallback", form), Is.EqualTo(expected));

    // Every field kind, authored (non-identifier) names, nested objects, enum wire values, arrays and files.
    [TestCase(Form.Valid, "title=Hi;" + None)]
    [TestCase(Form.Valid + "&display-name=D&ratio=1.5&enabled=true&day=2024-02-29&id=0f8fad5b-d9cb-469f-a165-70867728950e&state=delivered&tags=a&tags=b&scores=1&scores=2&states=in-transit&states=delivered&@attachments=a1.bin&@attachments=a2.bin&details.level=4&details.kind=delivered&extra.note=x&extra.priority=2",
        "title=Hi;display-name='D';count=3;ratio='1.5';enabled='True';day='2024-02-29';id='0f8fad5b-d9cb-469f-a165-70867728950e';state='Delivered';tags=['a','b'];scores=['1','2'];states=['InTransit','Delivered'];document='d.bin';attachments=['a1.bin','a2.bin'];details=n/'4'/'Delivered';extra='x'/'2'")]
    // Files under other names are not attachments.
    [TestCase(Form.Valid + "&@other=o.bin&@attachments=a1.bin", "attachments=['a1.bin']")]
    // Enum members also bind by CLR name, case-insensitively (#145).
    [TestCase(Form.Valid + "&state=InTransit&states=DELIVERED", "state='InTransit';tags=null;scores=null;states=['Delivered']")]
    // A nested object is created when any of its fields is posted.
    [TestCase(Form.Valid + "&extra.priority=2", "extra=null/'2'")]
    // Empty strings are values; an empty optional enum is absent.
    [TestCase(Form.Valid + "&display-name=", "display-name=''")]
    [TestCase(Form.Valid + "&tags=", "tags=['']")]
    [TestCase(Form.Valid + "&tags=a&tags=", "tags=['a','']")]
    [TestCase(Form.Valid + "&state=", "state=null")]
    [TestCase(Form.Valid + "&details.kind=", "details=n/null/null")]
#if !NET11_0_OR_GREATER
    // A present empty required string passes the required-field check; on .NET 11 the generated validation
    // registration then rejects it for minLength (see RejectedForms_NeverReachTheHandler).
    [TestCase("title=&count=3&@document=d.bin&details.name=n", "title=;display-name=null")]
#endif
    [TestCase("title=Hi&count=3&@document=d.bin&details.name=", "details=/null/null")]
    public async Task AcceptedForms_ReachTheHandlerWithTheBoundValues(string form, string expected)
    {
        var calls = HandlerCalls.Count(nameof(SubmitAllEndpoint));

        var described = await PostAsync("/forms/all", form);

        Assert.That(described, Does.StartWith("200 ").And.Contains(expected));
        Assert.That(HandlerCalls.Count(nameof(SubmitAllEndpoint)), Is.EqualTo(calls + 1));
    }

    // Missing or empty required fields, and empty non-string values, are validation problems keyed by authored name.
    [TestCase("title=Hi&@document=d.bin&details.name=n", "400 errors:count")]
    [TestCase("count=3&@document=d.bin&details.name=n", "400 errors:title")]
    [TestCase("title=Hi&count=3&details.name=n", "400 errors:document")]
    [TestCase("title=Hi&count=3&document=text&details.name=n", "400 errors:document")]
    [TestCase("title=Hi&count=3&@document=d.bin", "400 errors:details")]
    [TestCase("title=Hi&count=3&@document=d.bin&details.level=1", "400 errors:details.name")]
    [TestCase("unrelated=1", "400 errors:count,details,document,title")]
    [TestCase("title=Hi&count=&@document=d.bin&details.name=n", "400 errors:count")]
    [TestCase(Form.Valid + "&ratio=", "400 errors:ratio")]
    [TestCase(Form.Valid + "&enabled=", "400 errors:enabled")]
    [TestCase(Form.Valid + "&day=", "400 errors:day")]
    [TestCase(Form.Valid + "&id=", "400 errors:id")]
    [TestCase(Form.Valid + "&scores=", "400 errors:scores")]
    [TestCase(Form.Valid + "&scores=1&scores=", "400 errors:scores")]
    [TestCase(Form.Valid + "&states=", "400 errors:states")]
    [TestCase(Form.Valid + "&details.level=", "400 errors:details.level")]
    // Malformed values and unknown enum values are binding failures.
    [TestCase("title=Hi&count=abc&@document=d.bin&details.name=n", "400")]
    [TestCase(Form.Valid + "&ratio=abc", "400")]
    [TestCase(Form.Valid + "&enabled=maybe", "400")]
    [TestCase(Form.Valid + "&day=2024-13-01", "400")]
    [TestCase(Form.Valid + "&id=nope", "400")]
    [TestCase(Form.Valid + "&state=unknown", "400")]
    [TestCase(Form.Valid + "&scores=1&scores=x", "400")]
    [TestCase(Form.Valid + "&states=bogus", "400")]
    [TestCase(Form.Valid + "&details.level=zz", "400")]
    [TestCase(Form.Valid + "&details.kind=bad", "400")]
    [TestCase(Form.Valid + "&extra.priority=bad", "400")]
    // Repeated values of a single-valued field are rejected, including those the framework would parse once
    // joined with commas ("1,2" as the number 12).
    [TestCase(Form.Valid + "&count=4", "400 errors:count")]
    [TestCase(Form.Valid + "&ratio=1&ratio=2", "400 errors:ratio")]
    [TestCase(Form.Valid + "&details.level=1&details.level=2", "400 errors:details.level")]
    [TestCase(Form.Valid + "&state=delivered&state=in-transit", "400 errors:state")]
    [TestCase("", "400")]
#if NET11_0_OR_GREATER
    // Automatic validation registration on .NET 11 (#168): an empty title is present but violates minLength: 2.
    // ASP.NET Core validation keys the error by the CLR property name.
    [TestCase("title=&count=3&@document=d.bin&details.name=n", "400 errors:Title")]
#endif
    public async Task RejectedForms_NeverReachTheHandler(string form, string expected)
    {
        var calls = HandlerCalls.Count(nameof(SubmitAllEndpoint));

        var described = await PostAsync("/forms/all", form);

        Assert.That(described, Is.EqualTo(expected));
        Assert.That(HandlerCalls.Count(nameof(SubmitAllEndpoint)), Is.EqualTo(calls));
    }

    // Repeated plain-text fields are not rejected: like a handwritten endpoint, the values are joined with commas.
    [TestCase("title=a&title=b&count=3&@document=d.bin&details.name=n", "title=a,b;display-name=null")]
    [TestCase(Form.Valid + "&display-name=a&display-name=b", "title=Hi;display-name='a,b'")]
    public async Task RepeatedTextFields_BindLikeAHandwrittenEndpoint(string form, string expected)
    {
        await using var host = await TestHost.StartAsync(configureApp: static app => app.MapPost("/handwritten/text",
                ([FromForm(Name = "title")] string title, [FromForm(Name = "display-name")] string? displayName) =>
                    TypedResults.Ok(new TextEcho($"title={title};display-name={(displayName is null ? "null" : $"'{displayName}'")}")))
            .DisableAntiforgery());

        var handwritten = await Form.DescribeAsync(await host.Client.PostAsync("/handwritten/text", Form.Parse(form)));
        var generated = await Form.DescribeAsync(await host.Client.PostAsync("/forms/all", Form.Parse(form)));

        Assert.That(handwritten, Is.EqualTo("200 " + expected));
        Assert.That(generated, Does.StartWith(handwritten + ";"));
    }

    public sealed record TextEcho(string Summary);

    // Two fields reuse a component with an inline object: each occurrence binds its own values. One field is
    // named like the class of the generated helpers that the projection calls.
    [TestCase("sender.name=S&sender.address.city=A&sender.address.zip=1&recipient.address.city=B&recipient.address.zip=2&minimalOpenApiGeneratedEndpointRouteBuilderExtensions=h&labels=x",
        "200 sender='S'@A/'1';recipient=null@B/'2';helpers='h';labels=['x']")]
    [TestCase("sender.address.city=A&recipient.address.zip=2", "400 errors:recipient.address.city")]
    [TestCase("sender.address.city=A&recipient.name=R", "400 errors:recipient.address")]
    public async Task ReusedComponents_BindEachOccurrence(string form, string expected)
        => Assert.That(await PostAsync("/forms/parties", form), Is.EqualTo(expected));

    [TestCase("note=n&size=2", "200 note='n';size='2'")]
    [TestCase("note=", "200 note='';size=null")]
    [TestCase("size=", "400 errors:size")]
    [TestCase("size=x", "400")]
    public async Task OptionalForm(string form, string expected)
        => Assert.That(await PostAsync("/forms/optional", form), Is.EqualTo(expected));

    // Mark has an authored empty member: "" is a value of Mark, while "" for ShipmentState is a missing value.
    [TestCase("state=delivered&mark=flagged", "200 state=Delivered;mark=Flagged;optional-mark=null;marks=null")]
    [TestCase("state=delivered&mark=", "200 state=Delivered;mark=Empty;optional-mark=null;marks=null")]
    [TestCase("state=delivered&mark=flagged&optional-mark=", "200 state=Delivered;mark=Flagged;optional-mark='Empty';marks=null")]
    [TestCase("state=delivered&mark=flagged&optional-mark=flagged", "200 state=Delivered;mark=Flagged;optional-mark='Flagged';marks=null")]
    [TestCase("state=delivered&mark=flagged&marks=&marks=flagged", "200 state=Delivered;mark=Flagged;optional-mark=null;marks=['Empty','Flagged']")]
    [TestCase("state=&mark=flagged", "400 errors:state")]
    [TestCase("mark=flagged", "400 errors:state")]
    [TestCase("state=delivered", "400 errors:mark")]
    [TestCase("state=delivered&mark=flagged&optional-mark=bad", "400")]
    [TestCase("state=delivered&mark=flagged&marks=bad", "400")]
    public async Task EnumForm(string form, string expected)
        => Assert.That(await PostAsync("/forms/enums", form), Is.EqualTo(expected));

    [Test]
    public async Task NonFormContent_IsRejected()
    {
        var calls = HandlerCalls.Count(nameof(SubmitAllEndpoint));

        var json = await _host.Client.PostAsync("/forms/all", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));
        // A url-encoded form cannot carry the required file: the runtime binder answers 415, the Request Delegate
        // Generator binds it and the required-field check reports the missing file.
        var urlEncoded = await _host.Client.PostAsync("/forms/all", new FormUrlEncodedContent([new("title", "Hi"), new("count", "3"), new("details.name", "n")]));

        Assert.That((int)json.StatusCode, Is.EqualTo(415));
        Assert.That(await Form.DescribeAsync(urlEncoded), Is.AnyOf("415", "400 errors:document"));
        Assert.That(HandlerCalls.Count(nameof(SubmitAllEndpoint)), Is.EqualTo(calls));
    }

    [Test]
    public async Task UnreadableMultipartBody_IsABadRequest()
    {
        // A form that cannot be read fails binding before the required-field filter runs.
        var calls = HandlerCalls.Count(nameof(SubmitAllEndpoint));
        using var content = new StringContent("--xyz\r\nContent-Disposition: form-data; name=\"title\"\r\n\r\nHi", System.Text.Encoding.UTF8);
        content.Headers.ContentType = System.Net.Http.Headers.MediaTypeHeaderValue.Parse("multipart/form-data; boundary=xyz");

        using var response = await _host.Client.PostAsync("/forms/all", content);

        Assert.That(await Form.DescribeAsync(response), Is.EqualTo("400"));
        Assert.That(HandlerCalls.Count(nameof(SubmitAllEndpoint)), Is.EqualTo(calls));
    }

    private async Task<string> PostAsync(string path, string form)
    {
        using var content = Form.Parse(form);
        return await Form.DescribeAsync(await _host.Client.PostAsync(path, content));
    }
}