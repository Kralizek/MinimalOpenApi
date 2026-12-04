using System.Net.Http.Headers;
using System.Text.Json;

namespace MinimalOpenAPI.FormBindingTests;

/// <summary>Builds multipart requests from a compact description: <c>name=value</c> pairs separated by <c>&amp;</c>, <c>@name=file</c> for files.</summary>
internal static class Form
{
    public const string Valid = "title=Hi&count=3&@document=d.bin&details.name=n";

    public static MultipartFormDataContent Parse(string description)
    {
        var content = new MultipartFormDataContent();
        if (description.Length == 0)
            return content;

        foreach (var part in description.Split('&'))
        {
            var separator = part.IndexOf('=');
            var name = part[..separator];
            var value = part[(separator + 1)..];
            if (name.StartsWith('@'))
            {
                var file = new ByteArrayContent([1, 2, 3]);
                file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
                content.Add(file, name[1..], value);
            }
            else
            {
                content.Add(new StringContent(value), name);
            }
        }

        return content;
    }

    /// <summary>The status and, for 200, the echoed summary; for 400, the sorted validation error keys if any.</summary>
    public static async Task<string> DescribeAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        var status = (int)response.StatusCode;
        if (body.Length == 0)
            return status.ToString();

        using var document = JsonDocument.Parse(body);
        if (document.RootElement.TryGetProperty("summary", out var summary))
            return $"{status} {summary.GetString()}";
        if (document.RootElement.TryGetProperty("errors", out var errors))
            return $"{status} errors:{string.Join(",", errors.EnumerateObject().Select(static e => e.Name).Order(StringComparer.Ordinal))}";
        return $"{status} {body}";
    }
}