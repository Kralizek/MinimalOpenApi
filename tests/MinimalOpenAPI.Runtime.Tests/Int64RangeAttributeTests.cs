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

    [TestCase(2L, 10L, 1, false)]
    [TestCase(2L, 10L, 2, true)]
    [TestCase(long.MaxValue, long.MinValue, 0, false)]
    [TestCase(long.MaxValue, long.MinValue, int.MaxValue, false)]
    public void Int32_values_are_compared_without_conversion_through_double(long minimum, long maximum, int value, bool expected)
        => Assert.That(new Int64RangeAttribute(minimum, maximum).IsValid(value), Is.EqualTo(expected));

    [Test]
    public void An_empty_range_message_does_not_name_a_bit_width()
        => Assert.That(new Int64RangeAttribute(long.MaxValue, long.MinValue).FormatErrorMessage("Value"),
            Is.EqualTo("The field Value has no permitted integer value."));

    [Test]
    public void An_absent_optional_value_is_not_rejected()
        => Assert.That(new Int64RangeAttribute(1, 2).IsValid(null), Is.True);
}