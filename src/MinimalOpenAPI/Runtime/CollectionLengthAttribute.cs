#if NET10_0_OR_GREATER
using System.Collections;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;

using Microsoft.AspNetCore.Http;

namespace MinimalOpenAPI;

/// <summary>Validates item counts of generated arrays and multipart file lists without reflective Count lookup.</summary>
/// <param name="minimum">The inclusive minimum number of items.</param>
/// <param name="maximum">The inclusive maximum number of items.</param>
/// <remarks>Supports <see cref="ICollection"/> and <see cref="IReadOnlyCollection{T}"/> of <see cref="IFormFile"/>.</remarks>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class CollectionLengthAttribute(int minimum, int maximum)
    : ValidationAttribute("The field {0} must contain between {1} and {2} items.")
{
    /// <summary>The inclusive minimum number of items.</summary>
    public int Minimum { get; } = minimum;

    /// <summary>The inclusive maximum number of items.</summary>
    public int Maximum { get; } = maximum;

    /// <summary>Accepts an empty array when the framework represents an omitted optional parameter as empty.</summary>
    public bool AllowEmpty { get; set; }

    /// <inheritdoc />
    public override bool IsValid(object? value)
    {
        if (value is null)
            return true;
        var count = value switch
        {
            ICollection collection => collection.Count,
            IReadOnlyCollection<IFormFile> files => files.Count,
            _ => throw new InvalidOperationException("CollectionLength supports arrays, ICollection and multipart file lists.")
        };
        return (AllowEmpty && count == 0) || (count >= Minimum && count <= Maximum);
    }

    /// <inheritdoc />
    public override string FormatErrorMessage(string name)
        => string.Format(CultureInfo.CurrentCulture, ErrorMessageString, name, Minimum, Maximum);
}
#endif