using System.Collections;

using Microsoft.AspNetCore.Http;

namespace MinimalOpenAPI.Runtime.Tests;

[TestFixture]
public sealed class CollectionLengthAttributeTests
{
    [TestCase(0, false)]
    [TestCase(1, true)]
    [TestCase(2, true)]
    [TestCase(3, false)]
    public void Generated_arrays_obey_both_bounds(int length, bool expected)
        => Assert.That(new CollectionLengthAttribute(1, 2).IsValid(new int[length]), Is.EqualTo(expected));

    [Test]
    public void Absent_optional_arrays_do_not_violate_minimum_length()
        => Assert.That(new CollectionLengthAttribute(1, 2).IsValid(null), Is.True);

    [Test]
    public void Read_only_file_lists_need_no_reflective_Count_lookup()
    {
        var files = new ReadOnlyFiles();
        Assert.That(files, Is.Not.InstanceOf<ICollection>());
        Assert.That(new CollectionLengthAttribute(1, 2).IsValid(files), Is.True);
        Assert.That(new CollectionLengthAttribute(0, 0).IsValid(files), Is.False);
    }

    private sealed class ReadOnlyFiles : IReadOnlyCollection<IFormFile>
    {
        private readonly IFormFile[] _files = [new FormFile(Stream.Null, 0, 0, "files", "test.bin")];
        public int Count => _files.Length;
        public IEnumerator<IFormFile> GetEnumerator() => ((IEnumerable<IFormFile>)_files).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }
}