using MinimalOpenAPI.Samples.MultipartNested;
using MinimalOpenAPI.Samples.MultipartNested.Openapi.Endpoints;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>
/// Multipart request records, with files and nested records, are constructed directly: a test needs neither
/// a form nor a host, only an <see cref="Microsoft.AspNetCore.Http.IFormFile"/>.
/// </summary>
[TestFixture]
public sealed class MultipartHandlerTests
{
    [Test]
    public async Task UploadDocument_ReadsTheFileAndTheInlineNestedRecord()
    {
        var request = new UploadDocumentEndpointBase.Request
        {
            File = TestFiles.Create("file", "report.pdf", "%PDF"),
            Metadata = new UploadDocumentEndpointBase.RequestMetadata { Title = "Report", Source = "scanner" },
        };

        var result = await new UploadDocumentHandler().HandleAsync(request, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value!.FileName, Is.EqualTo("report.pdf"));
            Assert.That(result.Value.MetadataTitle, Is.EqualTo("Report"));
            Assert.That(result.Value.MetadataSource, Is.EqualTo("scanner"));
        });
    }

    [Test]
    public async Task UploadWithTag_ReadsTheNestedRecordOfAReferencedSchema()
    {
        var request = new UploadWithTagEndpointBase.Request
        {
            File = TestFiles.Create("file", "photo.png", "png"),
            Tag = new UploadWithTagEndpointBase.RequestTag { Name = "kind", Value = "holiday" },
        };

        var result = await new UploadWithTagHandler().HandleAsync(request, CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value!.TagName, Is.EqualTo("kind"));
            Assert.That(result.Value.TagValue, Is.EqualTo("holiday"));
        });
    }

    [Test]
    public async Task UploadNote_AcceptsARequestWithoutOptionalFields()
    {
        var result = await new UploadNoteHandler().HandleAsync(new UploadNoteEndpointBase.Request(), CancellationToken.None);

        Assert.Multiple(() =>
        {
            Assert.That(result.Value!.FileName, Is.Empty);
            Assert.That(result.Value.MetadataTitle, Is.Null);
        });
    }
}