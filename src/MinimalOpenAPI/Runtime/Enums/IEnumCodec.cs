#if NET10_0_OR_GREATER
using System.ComponentModel;

namespace MinimalOpenAPI.Enums;

/// <summary>
/// The wire codec of one MinimalOpenAPI-generated enum: how its values are read from and written to
/// JSON, route, query, header and form text. The source generator emits one implementation per
/// generated enum, with the mappings of its OpenAPI schema hardcoded (no reflection, lookup tables,
/// <see cref="Enum.TryParse{TEnum}(string?, out TEnum)"/> or <see cref="Enum.ToString()"/>).
/// </summary>
/// <remarks>
/// <para>
/// <see cref="TryParse"/> resolves text with this precedence, decided when the code is generated:
/// </para>
/// <list type="number">
///   <item>the exact authored OpenAPI value (ordinal comparison);</item>
///   <item>the exact generated C# member name, unless an authored value has that spelling;</item>
///   <item>a case-insensitive (<see cref="StringComparison.OrdinalIgnoreCase"/>) match across both,
///   only when it identifies a single member;</item>
///   <item>the same steps for the text without leading and trailing white space, unless an authored
///   value itself has leading or trailing white space;</item>
///   <item>otherwise the text is rejected.</item>
/// </list>
/// <para>
/// Numbers are never read as member ordinals: an authored numeric string such as <c>"1"</c> is an
/// ordinary value. <see cref="Format"/> returns the exact authored value of a defined member.
/// </para>
/// </remarks>
/// <typeparam name="TEnum">The generated enum.</typeparam>
[EditorBrowsable(EditorBrowsableState.Never)]
public interface IEnumCodec<TEnum>
    where TEnum : struct, Enum
{
    /// <summary>The name of the enum's schema, used in error messages.</summary>
    static abstract string SchemaName { get; }

    /// <summary>Parses wire text into a member, following the precedence described on <see cref="IEnumCodec{TEnum}"/>.</summary>
    /// <param name="value">The wire text.</param>
    /// <param name="result">The member, when the text is accepted.</param>
    /// <returns><see langword="true"/> when the text identifies exactly one member.</returns>
    static abstract bool TryParse(ReadOnlySpan<char> value, out TEnum result);

    /// <summary>Returns the exact authored value of <paramref name="value"/>.</summary>
    /// <returns>The authored value, or <see langword="null"/> when <paramref name="value"/> is not a defined member.</returns>
    static abstract string? Format(TEnum value);

    /// <summary>
    /// Returns the authored value of <paramref name="value"/> as UTF-8, for writers that accept UTF-8
    /// text. The result is empty when <paramref name="value"/> is not a defined member, when its
    /// authored value is empty, or when that value has no UTF-8 representation; callers then use
    /// <see cref="Format"/>.
    /// </summary>
    static abstract ReadOnlySpan<byte> FormatUtf8(TEnum value);
}
#endif