#if NET10_0_OR_GREATER
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace MinimalOpenAPI;

/// <summary>
/// Validates an inclusive integer range with 64-bit bounds, without floating-point conversion or reflection.
/// Generated code uses it for <c>int64</c> properties, and for any integer property whose authored bounds
/// leave no value of its CLR type.
/// </summary>
/// <param name="minimum">The inclusive lower bound.</param>
/// <param name="maximum">The inclusive upper bound. A value below the lower bound represents an empty range.</param>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class Int64RangeAttribute(long minimum, long maximum) : ValidationAttribute(
    minimum > maximum
        ? "The field {0} has no permitted integer value."
        : "The field {0} must be between {1} and {2}.")
{
    /// <summary>The inclusive lower bound.</summary>
    public long Minimum { get; } = minimum;

    /// <summary>The inclusive upper bound.</summary>
    public long Maximum { get; } = maximum;

    /// <inheritdoc />
    public override bool IsValid(object? value)
        => value switch
        {
            null => true,
            long number => number >= Minimum && number <= Maximum,
            int number => number >= Minimum && number <= Maximum,
            _ => false,
        };

    /// <inheritdoc />
    public override string FormatErrorMessage(string name)
        => string.Format(CultureInfo.CurrentCulture, ErrorMessageString, name, Minimum, Maximum);
}
#endif