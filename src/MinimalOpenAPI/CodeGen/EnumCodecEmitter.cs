using System.Text;

namespace MinimalOpenAPI.Generator.CodeGen;

/// <summary>
/// Emits the wire codec of a generated enum: a class implementing
/// <c>MinimalOpenAPI.Enums.IEnumCodec&lt;TEnum&gt;</c> whose parsing and formatting are hardcoded
/// from the enum's <see cref="EnumCodecModel"/> (switches and ordinal comparisons; no reflection,
/// lookup tables, <c>Enum.TryParse</c> or <c>Enum.ToString</c>).
/// </summary>
/// <remarks>
/// <para>
/// Method sizes are bounded so the JIT optimizes every method: a single switch over hundreds of
/// spellings is compiled without optimization ("MinOpts"), which made large codecs slower than
/// <c>Enum.TryParse</c>. Large enums are therefore split by text length, and a length with many
/// spellings is split again into ordinally sorted parts selected by binary search.
/// </para>
/// <para>
/// Ignoring case, ASCII spellings are grouped at generation time (ASCII case mapping does not
/// depend on the compiler host or the runtime). For a text length that has spellings with non-ASCII
/// characters, every spelling of that length is compared at run time and a text matching more than
/// one member is rejected, so the result follows the runtime's
/// <see cref="StringComparison.OrdinalIgnoreCase"/> rather than the casing tables of the compiler host.
/// </para>
/// </remarks>
internal static class EnumCodecEmitter
{
    /// <summary>The generated static class, in the contracts namespace, that holds every codec of a document.</summary>
    public const string ContainerName = "MinimalOpenApiEnumCodecs";

    /// <summary>Most cases of one generated switch or most comparisons of one generated method.</summary>
    internal const int MaxCasesPerMethod = 64;

    /// <summary>A length with more case-insensitive candidates than this compares upper-cased ASCII text in a switch.</summary>
    internal const int MaxLinearIgnoreCaseChecks = 8;

    /// <summary>Longest text upper-cased on the stack for the case-insensitive switch.</summary>
    private const int MaxStackFoldLength = 256;

    private const string Span = "global::System.ReadOnlySpan<char>";
    private const string EqualsIgnoreCase = "global::System.MemoryExtensions.Equals";
    private const string IgnoreCase = "global::System.StringComparison.OrdinalIgnoreCase";

    /// <summary>The fully qualified codec type of the generated enum <paramref name="enumName"/>.</summary>
    public static string CodecTypeName(string contractsNamespace, string enumName)
        => $"global::{contractsNamespace}.{ContainerName}.{CodecClassName(enumName)}";

    public static string CodecClassName(string enumName) => enumName + "Codec";

    /// <summary>Removes the line break that ends <paramref name="sb"/>, turning a trailing blank line into the end of the last line.</summary>
    public static void RemoveTrailingLineBreak(StringBuilder sb)
    {
        if (sb.Length > 0 && sb[sb.Length - 1] == (char)10)
            sb.Length -= sb.Length > 1 && sb[sb.Length - 2] == (char)13 ? 2 : 1;
    }

    /// <summary>Wraps the emitted codecs in the codec container class.</summary>
    public static void AppendContainer(StringBuilder sb, string codecs)
    {
        sb.AppendLine("/// <summary>Wire codecs of the enums generated for this OpenAPI document (MinimalOpenAPI infrastructure).</summary>");
        sb.AppendLine("[global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        TypeMapper.AppendGeneratedAttributes(sb);
        sb.AppendLine($"public static class {ContainerName}");
        sb.AppendLine("{");
        sb.Append(codecs);
        sb.AppendLine("}");
    }

    /// <summary>Emits the codec class of one enum, nested in the codec container.</summary>
    public static void AppendCodec(StringBuilder sb, string enumName, string enumType, EnumCodecModel model)
    {
        var writer = new CodecWriter(sb, enumType, model);
        writer.Write(enumName);
    }

    private sealed class CodecWriter
    {
        private readonly StringBuilder _sb;
        private readonly string _enumType;
        private readonly EnumCodecModel _model;
        private readonly List<(string Name, Action Body)> _methods = [];
        private bool _needsMatchHelper;

        public CodecWriter(StringBuilder sb, string enumType, EnumCodecModel model)
        {
            _sb = sb;
            _enumType = enumType;
            _model = model;
        }

        private string Member(string name) => $"{_enumType}.{name}";

        private void Line(string text = "") => _sb.AppendLine(text.Length == 0 ? string.Empty : "        " + text);

        public void Write(string enumName)
        {
            var className = CodecClassName(enumName);
            _sb.AppendLine($"    /// <summary>Wire codec of <see cref=\"{_enumType}\"/>: the values of the <c>{CSharpStringLiteral.Escape(enumName)}</c> schema.</summary>");
            _sb.AppendLine("    [global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
            _sb.AppendLine($"    public sealed class {className} : global::MinimalOpenAPI.Enums.IEnumCodec<{_enumType}>");
            _sb.AppendLine("    {");
            Line($"private {className}()");
            Line("{");
            Line("}");
            Line();
            Line("/// <inheritdoc />");
            Line($"public static string SchemaName => {CSharpStringLiteral.Quote(enumName)};");
            Line();
            WriteTryParse();
            WriteExact();
            WriteIgnoreCase();
            WriteFormat();

            for (var i = 0; i < _methods.Count; i++)
                _methods[i].Body();

            if (_needsMatchHelper)
            {
                Line($"private static void Match(ref int matches, ref {_enumType} result, {_enumType} member)");
                Line("{");
                Line("    if (matches == 0)");
                Line("    {");
                Line("        result = member;");
                Line("        matches = 1;");
                Line("    }");
                Line("    else if (result != member)");
                Line("    {");
                Line("        matches = 2;");
                Line("    }");
                Line("}");
                Line();
            }

            // Remove the blank line after the last member.
            RemoveTrailingLineBreak(_sb);
            _sb.AppendLine("    }");
            _sb.AppendLine();
        }

        private void WriteTryParse()
        {
            Line("/// <inheritdoc />");
            Line($"public static bool TryParse({Span} value, out {_enumType} result)");
            Line("{");
            Line("    if (TryParseExact(value, out result) || TryParseIgnoreCase(value, out result))");
            Line("        return true;");
            Line();
            if (_model.TrimmedRetry)
            {
                Line("    // Lowest precedence: the text without leading and trailing white space.");
                Line("    var trimmed = global::System.MemoryExtensions.Trim(value);");
                Line("    if (trimmed.Length != value.Length && trimmed.Length != 0");
                Line("        && (TryParseExact(trimmed, out result) || TryParseIgnoreCase(trimmed, out result)))");
                Line("        return true;");
                Line();
            }
            else
            {
                Line("    // No retry without leading and trailing white space: an authored value has such white space.");
            }

            Line("    result = default;");
            Line("    return false;");
            Line("}");
            Line();
        }

        // ── Exact (ordinal) matching ─────────────────────────────────────────────────────────────

        private void WriteExact()
        {
            Line($"private static bool TryParseExact({Span} value, out {_enumType} result)");
            Line("{");
            foreach (var shadow in _model.ShadowedNames)
                Line($"    // The C# name \"{CSharpStringLiteral.Escape(shadow.Text)}\" is the authored value of {shadow.Member}, which takes precedence.");

            if (_model.Exact.Count <= MaxCasesPerMethod)
            {
                WriteSwitch(_model.Exact, "    ");
            }
            else
            {
                Line("    switch (value.Length)");
                Line("    {");
                foreach (var bucket in _model.Exact.GroupBy(static s => s.Text.Length).OrderBy(static g => g.Key))
                {
                    var name = $"TryParseExactLength{bucket.Key}";
                    Line($"        case {bucket.Key}: return {name}(value, out result);");
                    var spellings = bucket.ToList();
                    Defer(name, () => WriteExactMethod(name, spellings));
                }

                Line("    }");
                Line();
            }

            Line("    result = default;");
            Line("    return false;");
            Line("}");
            Line();
        }

        private void WriteExactMethod(string name, IReadOnlyList<EnumSpelling> spellings)
        {
            Line($"private static bool {name}({Span} value, out {_enumType} result)");
            Line("{");
            if (spellings.Count <= MaxCasesPerMethod)
            {
                WriteSwitch(spellings, "    ");
                Line("    result = default;");
                Line("    return false;");
            }
            else
            {
                // Many spellings of one length: binary search over ordinally sorted parts.
                var sorted = spellings.OrderBy(static s => s.Text, StringComparer.Ordinal).ToList();
                var parts = Chunk(sorted, MaxCasesPerMethod);
                var partNames = new List<string>(parts.Count);
                for (var i = 0; i < parts.Count; i++)
                {
                    var partName = $"{name}Part{i}";
                    var part = parts[i];
                    partNames.Add(partName);
                    Defer(partName, () => WriteExactMethod(partName, part));
                }

                WriteBinarySearch(parts, partNames, 0, parts.Count, "    ");
            }

            Line("}");
            Line();
        }

        private void WriteBinarySearch(
            IReadOnlyList<IReadOnlyList<EnumSpelling>> parts,
            IReadOnlyList<string> partNames,
            int start,
            int end,
            string indent)
        {
            if (end - start == 1)
            {
                Line($"{indent}return {partNames[start]}(value, out result);");
                return;
            }

            var middle = (start + end) / 2;
            Line($"{indent}if (global::System.MemoryExtensions.SequenceCompareTo(value, {CSharpStringLiteral.Quote(parts[middle][0].Text)}) < 0)");
            Line($"{indent}{{");
            WriteBinarySearch(parts, partNames, start, middle, indent + "    ");
            Line($"{indent}}}");
            Line();
            WriteBinarySearch(parts, partNames, middle, end, indent);
        }

        private void WriteSwitch(IEnumerable<EnumSpelling> spellings, string indent)
        {
            Line($"{indent}switch (value)");
            Line($"{indent}{{");
            foreach (var spelling in spellings)
                Line($"{indent}    case {CSharpStringLiteral.Quote(spelling.Text)}: result = {Member(spelling.Member)}; return true;");
            Line($"{indent}}}");
            Line();
        }

        // ── Case-insensitive matching ────────────────────────────────────────────────────────────

        private void WriteIgnoreCase()
        {
            Line($"private static bool TryParseIgnoreCase({Span} value, out {_enumType} result)");
            Line("{");

            var lengths = _model.AllSpellings
                .Select(static s => s.Text.Length)
                .Distinct()
                .OrderBy(static length => length)
                .ToList();
            var cases = new List<(int Length, Action Write)>();
            var comments = new List<string>();
            foreach (var length in lengths)
            {
                var spellings = _model.AllSpellings.Where(s => s.Text.Length == length).Distinct().ToList();
                if (spellings.Any(static s => !EnumCodecModel.IsAscii(s.Text)))
                {
                    var name = $"TryParseIgnoreCaseLength{length}";
                    cases.Add((length, () => Line($"        case {length}: return {name}(value, out result);")));
                    Defer(name, () => WriteRuntimeVerifiedMethod(name, spellings));
                    continue;
                }

                var groups = _model.AsciiGroups.Where(g => g.Key.Length == length).ToList();
                foreach (var ambiguous in groups.Where(static g => g.Member is null))
                {
                    var spelledBy = string.Join(", ", ambiguous.Spellings.Select(static s => s.Member).Distinct(StringComparer.Ordinal));
                    comments.Add($"    // \"{CSharpStringLiteral.Escape(ambiguous.Key)}\" ignoring case is ambiguous ({spelledBy}) and rejected.");
                }

                var candidates = groups
                    .Where(static g => g.Member is not null)
                    .Select(static g => new EnumSpelling(g.Spellings[0].Text, g.Member!))
                    .ToList();
                if (candidates.Count == 0)
                    continue;

                if (candidates.Count <= MaxLinearIgnoreCaseChecks)
                {
                    cases.Add((length, () =>
                    {
                        Line($"        case {length}:");
                        foreach (var candidate in candidates)
                            WriteIgnoreCaseCheck(candidate, "            ");
                        Line("            break;");
                    }
                    ));
                }
                else
                {
                    var name = $"TryParseIgnoreCaseLength{length}";
                    cases.Add((length, () => Line($"        case {length}: return {name}(value, out result);")));
                    var keyed = groups
                        .Where(static g => g.Member is not null)
                        .Select(static g => new EnumSpelling(g.Key, g.Member!))
                        .ToList();
                    Defer(name, () => WriteAsciiIgnoreCaseMethod(name, length, candidates, keyed));
                }
            }

            foreach (var comment in comments)
                Line(comment);
            if (cases.Count > 0)
            {
                Line("    switch (value.Length)");
                Line("    {");
                foreach (var (_, write) in cases)
                    write();
                Line("    }");
                Line();
            }

            Line("    result = default;");
            Line("    return false;");
            Line("}");
            Line();
        }

        private void WriteIgnoreCaseCheck(EnumSpelling candidate, string indent)
        {
            Line($"{indent}if ({EqualsIgnoreCase}(value, {CSharpStringLiteral.Quote(candidate.Text)}, {IgnoreCase}))");
            Line($"{indent}{{");
            Line($"{indent}    result = {Member(candidate.Member)};");
            Line($"{indent}    return true;");
            Line($"{indent}}}");
        }

        /// <summary>
        /// Many ASCII candidates of one length: the text is upper-cased and matched in a switch (or, for
        /// very long spellings, compared one by one).
        /// </summary>
        private void WriteAsciiIgnoreCaseMethod(string name, int length, IReadOnlyList<EnumSpelling> candidates, IReadOnlyList<EnumSpelling> keyed)
        {
            Line($"private static bool {name}({Span} value, out {_enumType} result)");
            Line("{");
            if (length <= MaxStackFoldLength)
            {
                // OrdinalIgnoreCase never equates a non-ASCII character with an ASCII one, so text with
                // non-ASCII characters cannot match; ASCII text compares equal once upper-cased.
                var foldedName = $"{name}Folded";
                Line("    if (!global::System.Text.Ascii.IsValid(value))");
                Line("    {");
                Line("        result = default;");
                Line("        return false;");
                Line("    }");
                Line();
                Line($"    global::System.Span<char> folded = stackalloc char[{length}];");
                Line("    global::System.Text.Ascii.ToUpper(value, folded, out _);");
                Line($"    return {foldedName}(folded, out result);");
                Line("}");
                Line();
                Defer(foldedName, () => WriteExactMethod(foldedName, keyed));
                return;
            }

            var parts = Chunk(candidates, MaxCasesPerMethod);
            if (parts.Count == 1)
            {
                foreach (var candidate in candidates)
                    WriteIgnoreCaseCheck(candidate, "    ");
                Line("    result = default;");
                Line("    return false;");
            }
            else
            {
                for (var i = 0; i < parts.Count; i++)
                {
                    var partName = $"{name}Part{i}";
                    var part = parts[i];
                    Line($"    if ({partName}(value, out result))");
                    Line("        return true;");
                    Defer(partName, () =>
                    {
                        Line($"private static bool {partName}({Span} value, out {_enumType} result)");
                        Line("{");
                        foreach (var candidate in part)
                            WriteIgnoreCaseCheck(candidate, "    ");
                        Line("    result = default;");
                        Line("    return false;");
                        Line("}");
                        Line();
                    });
                }

                Line();
                Line("    result = default;");
                Line("    return false;");
            }

            Line("}");
            Line();
        }

        /// <summary>
        /// A length with non-ASCII spellings: every spelling is compared at run time, and the text is
        /// accepted only when the spellings it matches all belong to one member.
        /// </summary>
        private void WriteRuntimeVerifiedMethod(string name, IReadOnlyList<EnumSpelling> spellings)
        {
            _needsMatchHelper = true;
            Line($"private static bool {name}({Span} value, out {_enumType} result)");
            Line("{");
            Line("    // Non-ASCII spellings: the runtime decides which are equal ignoring case, and a text");
            Line("    // matching spellings of several members is rejected.");
            Line("    var matches = 0;");
            Line("    result = default;");
            var parts = Chunk(spellings, MaxCasesPerMethod);
            if (parts.Count == 1)
            {
                WriteMatchChecks(spellings, "    ");
            }
            else
            {
                for (var i = 0; i < parts.Count; i++)
                {
                    var partName = $"{name}Part{i}";
                    var part = parts[i];
                    Line($"    {partName}(value, ref matches, ref result);");
                    Defer(partName, () =>
                    {
                        Line($"private static void {partName}({Span} value, ref int matches, ref {_enumType} result)");
                        Line("{");
                        WriteMatchChecks(part, "    ");
                        Line("}");
                        Line();
                    });
                }
            }

            Line();
            Line("    if (matches == 1)");
            Line("        return true;");
            Line();
            Line("    result = default;");
            Line("    return false;");
            Line("}");
            Line();
        }

        private void WriteMatchChecks(IEnumerable<EnumSpelling> spellings, string indent)
        {
            foreach (var spelling in spellings)
            {
                Line($"{indent}if ({EqualsIgnoreCase}(value, {CSharpStringLiteral.Quote(spelling.Text)}, {IgnoreCase}))");
                Line($"{indent}    Match(ref matches, ref result, {Member(spelling.Member)});");
            }
        }

        // ── Formatting ──────────────────────────────────────────────────────────────────────────

        private void WriteFormat()
        {
            WriteFormatMethod(
                "Format",
                "string?",
                "null",
                static member => CSharpStringLiteral.Quote(member.Value),
                static _ => true);
            WriteFormatMethod(
                "FormatUtf8",
                "global::System.ReadOnlySpan<byte>",
                "default",
                static member => CSharpStringLiteral.Quote(member.Value) + "u8",
                static member => member.Value.Length > 0 && CSharpStringLiteral.IsWellFormedUtf16(member.Value));
        }

        /// <summary>
        /// Generated members have the values 0..n-1, so formatting is a jump table; enums with more
        /// members than one method should switch over are split by value range.
        /// </summary>
        private void WriteFormatMethod(string name, string returnType, string none, Func<EnumMember, string> literal, Func<EnumMember, bool> include)
        {
            var members = _model.Members;
            Line("/// <inheritdoc />");
            Line($"public static {returnType} {name}({_enumType} value)");
            Line("{");
            if (members.Count <= MaxCasesPerMethod * 4)
            {
                WriteFormatSwitch(members, literal, include, none);
            }
            else
            {
                var parts = Chunk(members, MaxCasesPerMethod * 4);
                for (var i = 0; i < parts.Count; i++)
                {
                    var partName = $"{name}Part{i}";
                    var part = parts[i];
                    var end = (i + 1) * MaxCasesPerMethod * 4;
                    Line(i < parts.Count - 1
                        ? $"    if ((int)value < {end}) return {partName}(value);"
                        : $"    return {partName}(value);");
                    Defer(partName, () =>
                    {
                        Line($"private static {returnType} {partName}({_enumType} value)");
                        Line("{");
                        WriteFormatSwitch(part, literal, include, none);
                        Line("}");
                        Line();
                    });
                }
            }

            Line("}");
            Line();
        }

        private void WriteFormatSwitch(IEnumerable<EnumMember> members, Func<EnumMember, string> literal, Func<EnumMember, bool> include, string none)
        {
            Line("    switch (value)");
            Line("    {");
            foreach (var member in members.Where(include))
                Line($"        case {Member(member.Name)}: return {literal(member)};");
            Line($"        default: return {none};");
            Line("    }");
        }

        private void Defer(string name, Action body) => _methods.Add((name, body));
    }

    private static List<IReadOnlyList<T>> Chunk<T>(IReadOnlyList<T> items, int size)
    {
        var chunks = new List<IReadOnlyList<T>>((items.Count + size - 1) / size);
        for (var i = 0; i < items.Count; i += size)
            chunks.Add(items.Skip(i).Take(size).ToList());
        return chunks;
    }
}