#if NET10_0_OR_GREATER
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace MinimalOpenAPI;

/// <summary>Validates an inclusive 64-bit integer range without floating-point conversion or reflection.</summary>
/// <param name="minimum">The inclusive lower bound.</param>
/// <param name="maximum">The inclusive upper bound. A value below the lower bound represents an empty range.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class Int64RangeAttribute(long minimum, long maximum) : ValidationAttribute(
    minimum > maximum
        ? "The field {0} has no permitted 64-bit integer value."
        : "The field {0} must be between {1} and {2}.")
{
    /// <summary>The inclusive lower bound.</summary>
    public long Minimum { get; } = minimum;

    /// <summary>The inclusive upper bound.</summary>
    public long Maximum { get; } = maximum;

    /// <inheritdoc />
    public override bool IsValid(object? value)
        => value is null || value is long number && number >= Minimum && number <= Maximum;

    /// <inheritdoc />
    public override string FormatErrorMessage(string name)
        => string.Format(CultureInfo.CurrentCulture, ErrorMessageString, name, Minimum, Maximum);
}
#endif