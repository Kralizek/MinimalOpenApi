namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>A generated enum member and the authored OpenAPI value it stands for.</summary>
internal readonly record struct EnumMember(string Name, string Value);

/// <summary>A spelling the codec accepts and the member it resolves to.</summary>
internal readonly record struct EnumSpelling(string Text, string Member);

/// <summary>
/// The spellings of one enum that are equal when compared with
/// <see cref="StringComparison.OrdinalIgnoreCase"/>, for spellings without non-ASCII characters.
/// </summary>
/// <param name="Key">The spellings upper-cased (ASCII only), which is how the codec compares them.</param>
/// <param name="Spellings">Every spelling of the group, in declaration order.</param>
/// <param name="Member">The member the group identifies, or <see langword="null"/> when it is ambiguous.</param>
internal sealed record EnumIgnoreCaseGroup(string Key, IReadOnlyList<EnumSpelling> Spellings, string? Member);

/// <summary>
/// The wire semantics of one generated enum, resolved from its authored values at generation time:
/// the C# members, the spellings each one accepts and their precedence. The codec emitted from it
/// (<see cref="EnumCodecEmitter"/>) does no analysis at run time, except where comparing non-ASCII
/// text ignoring case depends on the runtime's casing tables.
/// </summary>
internal sealed class EnumCodecModel
{
    private EnumCodecModel(
        IReadOnlyList<EnumMember> members,
        IReadOnlyList<EnumSpelling> exact,
        IReadOnlyList<EnumSpelling> shadowedNames,
        IReadOnlyList<EnumSpelling> allSpellings,
        IReadOnlyList<EnumIgnoreCaseGroup> asciiGroups,
        bool trimmedRetry)
    {
        Members = members;
        Exact = exact;
        ShadowedNames = shadowedNames;
        AllSpellings = allSpellings;
        AsciiGroups = asciiGroups;
        TrimmedRetry = trimmedRetry;
    }

    /// <summary>The members in declaration order, one per distinct authored value.</summary>
    public IReadOnlyList<EnumMember> Members { get; }

    /// <summary>
    /// Spellings matched exactly (ordinal), most important first: every authored value, then every
    /// C# member name that no authored value spells. Each text appears once.
    /// </summary>
    public IReadOnlyList<EnumSpelling> Exact { get; }

    /// <summary>C# member names spelled like another member's authored value; that value wins.</summary>
    public IReadOnlyList<EnumSpelling> ShadowedNames { get; }

    /// <summary>Every authored value and every C# member name, with the member each belongs to.</summary>
    public IReadOnlyList<EnumSpelling> AllSpellings { get; }

    /// <summary>
    /// Case-insensitive groups of the ASCII spellings that contain letters. Spellings with
    /// non-ASCII characters are compared at run time instead (see <see cref="EnumCodecEmitter"/>).
    /// </summary>
    public IReadOnlyList<EnumIgnoreCaseGroup> AsciiGroups { get; }

    /// <summary>
    /// Whether text with leading or trailing white space is retried without it. Not when an authored
    /// value has such white space itself: the retry could then select another member than the
    /// authored value the text was meant to be.
    /// </summary>
    public bool TrimmedRetry { get; }

    /// <summary>Returns the member that has <paramref name="value"/> as its authored value.</summary>
    public string? MemberForValue(string value)
    {
        foreach (var member in Members)
        {
            if (string.Equals(member.Value, value, StringComparison.Ordinal))
                return member.Name;
        }

        return null;
    }

    public static EnumCodecModel Create(IReadOnlyList<string> values)
    {
        var members = CreateMembers(values);

        // 1. Exact authored values. 2. Exact C# names, unless an authored value spells them.
        var exact = new List<EnumSpelling>(members.Count * 2);
        var exactTexts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var member in members)
        {
            exactTexts.Add(member.Value, member.Name);
            exact.Add(new EnumSpelling(member.Value, member.Name));
        }

        var shadowed = new List<EnumSpelling>();
        foreach (var member in members)
        {
            if (exactTexts.TryGetValue(member.Name, out var owner))
            {
                if (!string.Equals(owner, member.Name, StringComparison.Ordinal))
                    shadowed.Add(new EnumSpelling(member.Name, owner));
                continue;
            }

            exactTexts.Add(member.Name, member.Name);
            exact.Add(new EnumSpelling(member.Name, member.Name));
        }

        // 3. Case-insensitive matches across both sets. Shadowed C# names keep their own member here,
        // so a case variant of them is ambiguous rather than silently resolved to either member.
        var all = new List<EnumSpelling>(members.Count * 2);
        foreach (var member in members)
            all.Add(new EnumSpelling(member.Value, member.Name));
        foreach (var member in members)
            all.Add(new EnumSpelling(member.Name, member.Name));

        var groups = new Dictionary<string, List<EnumSpelling>>(StringComparer.Ordinal);
        var order = new List<string>();
        foreach (var spelling in all)
        {
            if (!IsAscii(spelling.Text) || !HasAsciiLetter(spelling.Text))
                continue;

            var key = AsciiUpper(spelling.Text);
            if (!groups.TryGetValue(key, out var group))
            {
                groups.Add(key, group = []);
                order.Add(key);
            }

            if (!group.Contains(spelling))
                group.Add(spelling);
        }

        var asciiGroups = order
            .Select(key =>
            {
                var spellings = groups[key];
                var groupMembers = spellings.Select(static s => s.Member).Distinct(StringComparer.Ordinal).ToList();
                return new EnumIgnoreCaseGroup(key, spellings, groupMembers.Count == 1 ? groupMembers[0] : null);
            })
            .ToList();

        var trimmedRetry = !members.Any(static m => m.Value.Length > 0
            && (char.IsWhiteSpace(m.Value[0]) || char.IsWhiteSpace(m.Value[m.Value.Length - 1])));

        return new EnumCodecModel(members, exact, shadowed, all, asciiGroups, trimmedRetry);
    }

    /// <summary>
    /// One member per distinct authored value. Members keep the identifier
    /// <see cref="TypeMapper.ToEnumMemberName"/> derives; a value whose identifier is already taken by
    /// an earlier member (which did not compile before) gets the smallest free numeric suffix, so no
    /// member of an enum that compiled before changes its name or value.
    /// </summary>
    private static List<EnumMember> CreateMembers(IReadOnlyList<string> values)
    {
        var distinct = new List<string>(values.Count);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            if (seen.Add(value))
                distinct.Add(value);
        }

        var natural = distinct.Select(TypeMapper.ToEnumMemberName).ToList();
        var taken = new HashSet<string>(natural, StringComparer.Ordinal);
        var assigned = new HashSet<string>(StringComparer.Ordinal);
        var members = new List<EnumMember>(distinct.Count);
        for (var i = 0; i < distinct.Count; i++)
        {
            var name = natural[i];
            if (!assigned.Add(name))
            {
                var suffix = 2;
                while (taken.Contains(name + suffix.ToString(System.Globalization.CultureInfo.InvariantCulture)))
                    suffix++;
                name += suffix.ToString(System.Globalization.CultureInfo.InvariantCulture);
                taken.Add(name);
                assigned.Add(name);
            }

            members.Add(new EnumMember(name, distinct[i]));
        }

        return members;
    }

    public static bool IsAscii(string text)
    {
        foreach (var c in text)
        {
            if (c > '\u007f')
                return false;
        }

        return true;
    }

    private static bool HasAsciiLetter(string text)
    {
        foreach (var c in text)
        {
            if (c is >= 'a' and <= 'z' or >= 'A' and <= 'Z')
                return true;
        }

        return false;
    }

    /// <summary>Upper-cases ASCII letters only: for ASCII text this is exactly what <see cref="StringComparison.OrdinalIgnoreCase"/> compares.</summary>
    public static string AsciiUpper(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            if (chars[i] is >= 'a' and <= 'z')
                chars[i] = (char)(chars[i] - 32);
        }

        return new string(chars);
    }
}