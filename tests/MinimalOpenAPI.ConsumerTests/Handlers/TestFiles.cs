using System.Text;

using Microsoft.AspNetCore.Http;

namespace MinimalOpenAPI.ConsumerTests.Handlers;

/// <summary>Creates uploaded files for multipart handler tests with ASP.NET Core's public <see cref="FormFile"/>.</summary>
internal static class TestFiles
{
    public static IFormFile Create(string name, string fileName, string content, string contentType = "text/plain")
    {
        var bytes = Encoding.UTF8.GetBytes(content);
        return new FormFile(new MemoryStream(bytes), 0, bytes.Length, name, fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType,
        };
    }
}