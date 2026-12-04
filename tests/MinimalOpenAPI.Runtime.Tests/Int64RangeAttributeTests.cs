namespace MinimalOpenAPI.Runtime.Tests;

[TestFixture]
public sealed class Int64RangeAttributeTests
{
    [TestCase(9007199254740993L, 9007199254740993L, 9007199254740992L, false)]
    [TestCase(9007199254740993L, 9007199254740993L, 9007199254740993L, true)]
    [TestCase(9223372036854775805L, 9223372036854775806L, long.MaxValue, false)]
    [TestCase(9223372036854775805L, 9223372036854775806L, 9223372036854775806L, true)]
    [TestCase(-9223372036854775807L, -9223372036854775806L, long.MinValue, false)]
    [TestCase(-9223372036854775807L, -9223372036854775806L, -9223372036854775807L, true)]
    [TestCase(long.MaxValue, long.MinValue, 0L, false)]
    public void Integral_comparison_does_not_round_to_double(long minimum, long maximum, long value, bool expected)
        => Assert.That(new Int64RangeAttribute(minimum, maximum).IsValid(value), Is.EqualTo(expected));

    [Test]
    public void An_absent_optional_value_is_not_rejected()
        => Assert.That(new Int64RangeAttribute(1, 2).IsValid(null), Is.True);
}