using System.Text;

using MinimalOpenAPI.Abstractions.Models;

namespace MinimalOpenAPI.Generator.CodeGen.Experimental;

// ─────────────────────────────────────────────────────────────────────────────────────────────
// SPIKE (#141) — experimental enum codec generation. NOT production code.
//
// Enabled only when the consumer sets the MSBuild property MinimalOpenApiExperimentalEnumCodecs
// (exposed through CompilerVisibleProperty). When it is unset the generator output is unchanged.
//
//   Generic      codecs implement MinimalOpenAPI.Experimental.IEnumCodec<TEnum>; enums use the
//                reusable CodecEnumJsonConverter<TEnum, TCodec> from the spike runtime library.
//   Specialized  codecs are plain static classes; every enum gets its own generated JsonConverter.
//   BodyFix      baseline output plus [FromBody] on scalar/enum JSON request bodies only.
//
// The mode travels through a [ThreadStatic] set around the synchronous source-output callback.
// That is a spike shortcut; a real implementation would thread an options record explicitly.
// ─────────────────────────────────────────────────────────────────────────────────────────────

internal enum EnumCodecMode
{
    Off,
    BodyFix,
    Generic,
    Specialized,
}

internal static class ExperimentalEnumCodecs
{
    public const string PropertyKey = "build_property.MinimalOpenApiExperimentalEnumCodecs";

    [ThreadStatic] private static EnumCodecMode _current;

    public static EnumCodecMode Current
    {
        get => _current;
        set => _current = value;
    }

    public static bool CodecsEnabled => _current is EnumCodecMode.Generic or EnumCodecMode.Specialized;

    public static bool BodyFixEnabled => _current != EnumCodecMode.Off;

    public static EnumCodecMode Parse(string? value)
        => value?.Trim().ToLowerInvariant() switch
        {
            "generic" => EnumCodecMode.Generic,
            "specialized" => EnumCodecMode.Specialized,
            "bodyfix" => EnumCodecMode.BodyFix,
            _ => EnumCodecMode.Off,
        };

    public const string ContainerName = "MinimalOpenApiEnumCodecs";

    public static string CodecName(string enumName) => $"{ContainerName}.{enumName}Codec";

    public static string ConverterTypeOf(string enumName)
        => Current == EnumCodecMode.Generic
            ? $"global::MinimalOpenAPI.Experimental.CodecEnumJsonConverter<{enumName}, {CodecName(enumName)}>"
            : $"{ContainerName}.{enumName}JsonConverter";
}

/// <summary>One accepted spelling and the member it resolves to.</summary>
internal readonly record struct EnumSpelling(string Text, string Member);

/// <summary>Generation-time resolution of the matching precedence for one enum.</summary>
internal sealed class EnumCodecModel
{
    public EnumCodecModel(
        IReadOnlyList<(string Member, string Value)> members,
        IReadOnlyList<EnumSpelling> exact,
        IReadOnlyList<EnumSpelling> ignoreCase,
        IReadOnlyList<string> ambiguousFolds,
        IReadOnlyList<EnumSpelling> shadowedClrNames,
        IReadOnlyList<string> renamedMembers,
        int maxLength)
    {
        Members = members;
        Exact = exact;
        IgnoreCase = ignoreCase;
        AmbiguousFolds = ambiguousFolds;
        ShadowedClrNames = shadowedClrNames;
        RenamedMembers = renamedMembers;
        MaxLength = maxLength;
    }

    /// <summary>Declared members (CLR identifier, authored value) in declaration order.</summary>
    public IReadOnlyList<(string Member, string Value)> Members { get; }

    /// <summary>Exact (ordinal) spellings: authored values first, then non-shadowed CLR names; deduplicated.</summary>
    public IReadOnlyList<EnumSpelling> Exact { get; }

    /// <summary>One representative per unambiguous ordinal-ignore-case group.</summary>
    public IReadOnlyList<EnumSpelling> IgnoreCase { get; }

    /// <summary>Case-folded spellings that identify more than one member and are therefore rejected.</summary>
    public IReadOnlyList<string> AmbiguousFolds { get; }

    /// <summary>CLR names that equal another member's authored value (the authored value wins).</summary>
    public IReadOnlyList<EnumSpelling> ShadowedClrNames { get; }

    /// <summary>Members that needed a disambiguating suffix because their identifiers collided.</summary>
    public IReadOnlyList<string> RenamedMembers { get; }

    public int MaxLength { get; }

    /// <summary>
    /// Resolves the precedence: exact authored value, exact CLR name, unambiguous case-insensitive
    /// match across both sets, reject. Pure function of the schema — no per-request analysis.
    /// </summary>
    public static EnumCodecModel Create(IReadOnlyList<string> values)
    {
        // Members. Baseline behaviour is kept for every enum that compiles today; identifiers that
        // collide (which today fail with CS0102) get a numeric suffix — a proposal, see the report.
        var distinctValues = new List<string>();
        var seenValues = new HashSet<string>(StringComparer.Ordinal);
        foreach (var value in values)
        {
            if (seenValues.Add(value))
                distinctValues.Add(value); // a duplicated authored value is one member
        }

        // Pass 1: natural identifiers. Pass 2: the first occurrence keeps its identifier; later
        // colliding ones get the smallest numeric suffix not used by any natural identifier.
        var natural = distinctValues.Select(TypeMapper.ToEnumMemberName).ToList();
        var taken = new HashSet<string>(natural, StringComparer.Ordinal);
        var assigned = new HashSet<string>(StringComparer.Ordinal);
        var members = new List<(string Member, string Value)>();
        var renamed = new List<string>();
        for (var i = 0; i < distinctValues.Count; i++)
        {
            var member = natural[i];
            if (!assigned.Add(member))
            {
                var suffix = 2;
                while (taken.Contains(member + suffix)) suffix++;
                member += suffix;
                taken.Add(member);
                assigned.Add(member);
                renamed.Add(member);
            }

            members.Add((member, distinctValues[i]));
        }

        // 1. exact authored values.
        var exact = new List<EnumSpelling>();
        var exactTexts = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (member, value) in members)
        {
            exactTexts[value] = member;
            exact.Add(new EnumSpelling(value, member));
        }

        // 2. exact CLR names that no authored value already claims.
        var shadowed = new List<EnumSpelling>();
        foreach (var (member, _) in members)
        {
            if (exactTexts.TryGetValue(member, out var owner))
            {
                if (!string.Equals(owner, member, StringComparison.Ordinal))
                    shadowed.Add(new EnumSpelling(member, owner)); // CLR name of `member` resolves to `owner`
                continue;
            }

            exactTexts[member] = member;
            exact.Add(new EnumSpelling(member, member));
        }

        // 3. case-insensitive groups across both sets (including shadowed CLR names, which keep a
        //    shadowed member in the group so the group becomes ambiguous instead of silently
        //    resolving to whichever spelling was declared first).
        var groups = new Dictionary<string, (string Representative, HashSet<string> Members)>(StringComparer.Ordinal);
        var order = new List<string>();
        void AddToGroup(string text, string member)
        {
            var fold = Fold(text);
            if (!groups.TryGetValue(fold, out var group))
            {
                group = (text, new HashSet<string>(StringComparer.Ordinal));
                groups[fold] = group;
                order.Add(fold);
            }

            group.Members.Add(member);
        }

        foreach (var (member, value) in members)
            AddToGroup(value, member);
        foreach (var (member, _) in members)
            AddToGroup(member, member);

        var ignoreCase = new List<EnumSpelling>();
        var ambiguous = new List<string>();
        foreach (var fold in order)
        {
            var group = groups[fold];
            if (group.Members.Count == 1)
            {
                // A spelling without cased characters ("1", "") has no other casing: the exact
                // switch already covers it, so no case-insensitive branch is emitted.
                if (HasCasedCharacter(group.Representative))
                    ignoreCase.Add(new EnumSpelling(group.Representative, group.Members.First()));
            }
            else
                ambiguous.Add(fold);
        }

        var maxLength = 0;
        foreach (var spelling in exact)
            maxLength = Math.Max(maxLength, spelling.Text.Length);

        return new EnumCodecModel(members, exact, ignoreCase, ambiguous, shadowed, renamed, maxLength);
    }

    /// <summary>
    /// Generation-time approximation of <see cref="StringComparison.OrdinalIgnoreCase"/>: simple
    /// per-UTF-16-unit invariant upper-casing. On .NET (Core) hosts this matches the runtime
    /// comparison for ASCII and almost all BMP letters; on a .NET Framework compiler host it may
    /// differ for some non-ASCII letters (see the spike report).
    /// </summary>
    private static bool HasCasedCharacter(string text)
    {
        foreach (var c in text)
        {
            if (char.ToUpperInvariant(c) != c || char.ToLowerInvariant(c) != c)
                return true;
        }

        return false;
    }

    public static string Fold(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
            chars[i] = char.ToUpperInvariant(chars[i]);
        return new string(chars);
    }
}

internal static class EnumCodecEmitter
{
    /// <summary>Emits the enum declaration, its codec and (Specialized) its converter.</summary>
    public static void EmitEnum(StringBuilder sb, string name, OpenApiSchema schema, bool preserveWireValues, string generatedCodeAttribute)
    {
        var model = EnumCodecModel.Create(schema.Enum!);

        sb.AppendLine($"/// <summary>Generated enum for schema <c>{name}</c>.</summary>");
        sb.AppendLine(generatedCodeAttribute);
        sb.AppendLine($"[JsonConverter(typeof({ExperimentalEnumCodecs.ConverterTypeOf(name)}))]");
        sb.AppendLine($"public enum {name}");
        sb.AppendLine("{");
        for (var i = 0; i < model.Members.Count; i++)
        {
            var (member, value) = model.Members[i];
            // Keep exactly the attributes the baseline emits: consumers that register their own
            // JsonStringEnumConverter in JsonSerializerOptions.Converters (which beats this
            // type-level attribute) must not observe a change.
            if (preserveWireValues)
                sb.AppendLine($"    [JsonStringEnumMemberName({Literal(value)})]");
            sb.Append($"    {member}");
            sb.AppendLine(i < model.Members.Count - 1 ? "," : string.Empty);
        }

        sb.AppendLine("}");
        sb.AppendLine();

        EmitCodec(sb, name, model);
    }

    private static void EmitCodec(StringBuilder sb, string name, EnumCodecModel model)
    {
        var enumType = $"global::{CurrentNamespace}.{name}";
        var generic = ExperimentalEnumCodecs.Current == EnumCodecMode.Generic;

        sb.AppendLine($"public static partial class {ExperimentalEnumCodecs.ContainerName}");
        sb.AppendLine("{");
        sb.AppendLine($"    /// <summary>Generated wire codec for <see cref=\"{enumType}\"/> (spike #141).</summary>");
        sb.AppendLine("    [global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        if (generic)
            sb.AppendLine($"    public sealed class {name}Codec : global::MinimalOpenAPI.Experimental.IEnumCodec<{enumType}>");
        else
            sb.AppendLine($"    public static class {name}Codec");
        sb.AppendLine("    {");
        if (generic)
            sb.AppendLine($"        private {name}Codec() {{ }}");
        sb.AppendLine($"        public static string SchemaName => {Literal(name)};");
        sb.AppendLine($"        public static int MaxLength => {model.MaxLength};");
        sb.AppendLine();

        foreach (var shadow in model.ShadowedClrNames)
            sb.AppendLine($"        // CLR name '{Escape(shadow.Text)}' is shadowed by the authored value of {shadow.Member}.");
        foreach (var fold in model.AmbiguousFolds)
            sb.AppendLine($"        // Case-insensitive spelling '{Escape(fold)}' is ambiguous and rejected.");

        // Large enums: one method per length bucket. A single switch over hundreds of spellings
        // exceeds the JIT's optimization limits (measured: "Tier-0 switched MinOpts" for 1000 cases),
        // which made a 500-member codec slower than Enum.TryParse.
        var bucketed = model.Exact.Count > BucketThreshold;
        sb.AppendLine($"        public static bool TryParse(global::System.ReadOnlySpan<char> value, out {enumType} result)");
        sb.AppendLine("        {");
        if (bucketed)
        {
            sb.AppendLine("            switch (value.Length)");
            sb.AppendLine("            {");
            foreach (var bucket in model.Exact.GroupBy(s => s.Text.Length).OrderBy(g => g.Key))
                sb.AppendLine($"                case {bucket.Key}: if (Exact{bucket.Key}(value, out result)) return true; break;");
            sb.AppendLine("            }");
        }
        else
        {
            EmitExactSwitch(sb, model.Exact, enumType, "            ");
        }

        sb.AppendLine();
        sb.AppendLine("            return TryParseIgnoreCase(value, out result);");
        sb.AppendLine("        }");
        sb.AppendLine();

        if (bucketed)
        {
            foreach (var bucket in model.Exact.GroupBy(s => s.Text.Length).OrderBy(g => g.Key))
            {
                sb.AppendLine($"        private static bool Exact{bucket.Key}(global::System.ReadOnlySpan<char> value, out {enumType} result)");
                sb.AppendLine("        {");
                EmitExactSwitch(sb, bucket.ToList(), enumType, "            ");
                sb.AppendLine("            result = default;");
                sb.AppendLine("            return false;");
                sb.AppendLine("        }");
                sb.AppendLine();
            }
        }

        sb.AppendLine($"        private static bool TryParseIgnoreCase(global::System.ReadOnlySpan<char> value, out {enumType} result)");
        sb.AppendLine("        {");
        var byLength = model.IgnoreCase.GroupBy(s => s.Text.Length).OrderBy(g => g.Key).ToList();
        if (byLength.Count > 0)
        {
            sb.AppendLine("            switch (value.Length)");
            sb.AppendLine("            {");
            foreach (var bucket in byLength)
            {
                if (bucketed)
                {
                    sb.AppendLine($"                case {bucket.Key}: return IgnoreCase{bucket.Key}(value, out result);");
                    continue;
                }

                sb.AppendLine($"                case {bucket.Key}:");
                EmitIgnoreCaseChecks(sb, bucket, enumType, "                    ");
                sb.AppendLine("                    break;");
            }

            sb.AppendLine("            }");
            sb.AppendLine();
        }

        sb.AppendLine("            result = default;");
        sb.AppendLine("            return false;");
        sb.AppendLine("        }");
        sb.AppendLine();

        if (bucketed)
        {
            foreach (var bucket in byLength)
            {
                sb.AppendLine($"        private static bool IgnoreCase{bucket.Key}(global::System.ReadOnlySpan<char> value, out {enumType} result)");
                sb.AppendLine("        {");
                EmitIgnoreCaseChecks(sb, bucket, enumType, "            ");
                sb.AppendLine("            result = default;");
                sb.AppendLine("            return false;");
                sb.AppendLine("        }");
                sb.AppendLine();
            }
        }

        sb.AppendLine($"        public static bool TryParse(string? value, out {enumType} result)");
        sb.AppendLine("        {");
        sb.AppendLine("            if (value is null) { result = default; return false; }");
        sb.AppendLine("            return TryParse(global::System.MemoryExtensions.AsSpan(value), out result);");
        sb.AppendLine("        }");
        sb.AppendLine();

        sb.AppendLine($"        public static string? Format({enumType} value)");
        sb.AppendLine("        {");
        sb.AppendLine("            switch (value)");
        sb.AppendLine("            {");
        foreach (var (member, value) in model.Members)
            sb.AppendLine($"                case {enumType}.{member}: return {Literal(value)};");
        sb.AppendLine("                default: return null;");
        sb.AppendLine("            }");
        sb.AppendLine("        }");

        if (!generic)
        {
            sb.AppendLine();
            EmitSpecializedJsonHelpers(sb, name, enumType);
        }

        sb.AppendLine("    }");

        if (!generic)
        {
            sb.AppendLine();
            EmitSpecializedConverter(sb, name, enumType);
            sb.AppendLine();
            EmitSpecializedParameter(sb, name, enumType);
        }

        sb.AppendLine("}");
        sb.AppendLine();
    }

    /// <summary>Spellings above which the parser is split into per-length methods.</summary>
    private const int BucketThreshold = 64;

    private static void EmitExactSwitch(StringBuilder sb, IReadOnlyList<EnumSpelling> spellings, string enumType, string indent)
    {
        sb.AppendLine($"{indent}switch (value)");
        sb.AppendLine($"{indent}{{");
        foreach (var spelling in spellings)
            sb.AppendLine($"{indent}    case {Literal(spelling.Text)}: result = {enumType}.{spelling.Member}; return true;");
        sb.AppendLine($"{indent}}}");
    }

    private static void EmitIgnoreCaseChecks(StringBuilder sb, IEnumerable<EnumSpelling> spellings, string enumType, string indent)
    {
        foreach (var spelling in spellings)
            sb.AppendLine($"{indent}if (global::System.MemoryExtensions.Equals(value, {Literal(spelling.Text)}, global::System.StringComparison.OrdinalIgnoreCase)) {{ result = {enumType}.{spelling.Member}; return true; }}");
    }

    private static void EmitSpecializedJsonHelpers(StringBuilder sb, string name, string enumType)
    {
        sb.AppendLine($"        public static bool TryRead(ref global::System.Text.Json.Utf8JsonReader reader, out {enumType} result)");
        sb.AppendLine("        {");
        sb.AppendLine("            var byteLength = reader.HasValueSequence ? reader.ValueSequence.Length : reader.ValueSpan.Length;");
        sb.AppendLine("            if (byteLength > (long)MaxLength * 6) { result = default; return false; }");
        sb.AppendLine("            global::System.Span<char> buffer = byteLength <= 256 ? stackalloc char[(int)byteLength] : new char[(int)byteLength];");
        sb.AppendLine("            var written = reader.CopyString(buffer);");
        sb.AppendLine("            return TryParse(buffer.Slice(0, written), out result);");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine($"        public static string FormatOrThrow({enumType} value)");
        sb.AppendLine($"            => Format(value) ?? throw new global::System.Text.Json.JsonException(\"The value '\" + value.ToString() + \"' is not a defined member of '{Escape(name)}' and has no wire representation.\");");
    }

    private static void EmitSpecializedConverter(StringBuilder sb, string name, string enumType)
    {
        var codec = $"{name}Codec";
        sb.AppendLine($"    /// <summary>Generated JSON converter for <see cref=\"{enumType}\"/> (spike #141).</summary>");
        sb.AppendLine("    [global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        sb.AppendLine($"    public sealed class {name}JsonConverter : global::System.Text.Json.Serialization.JsonConverter<{enumType}>");
        sb.AppendLine("    {");
        sb.AppendLine($"        public override {enumType} Read(ref global::System.Text.Json.Utf8JsonReader reader, global::System.Type typeToConvert, global::System.Text.Json.JsonSerializerOptions options)");
        sb.AppendLine("        {");
        sb.AppendLine("            if (reader.TokenType != global::System.Text.Json.JsonTokenType.String)");
        sb.AppendLine($"                throw new global::System.Text.Json.JsonException(\"Expected a JSON string for '{Escape(name)}'.\");");
        sb.AppendLine($"            return {codec}.TryRead(ref reader, out var result) ? result : throw new global::System.Text.Json.JsonException(\"The JSON value is not a valid '{Escape(name)}' value.\");");
        sb.AppendLine("        }");
        sb.AppendLine();
        sb.AppendLine($"        public override void Write(global::System.Text.Json.Utf8JsonWriter writer, {enumType} value, global::System.Text.Json.JsonSerializerOptions options)");
        sb.AppendLine($"            => writer.WriteStringValue({codec}.FormatOrThrow(value));");
        sb.AppendLine();
        sb.AppendLine($"        public override {enumType} ReadAsPropertyName(ref global::System.Text.Json.Utf8JsonReader reader, global::System.Type typeToConvert, global::System.Text.Json.JsonSerializerOptions options)");
        sb.AppendLine($"            => {codec}.TryRead(ref reader, out var result) ? result : throw new global::System.Text.Json.JsonException(\"The JSON property name is not a valid '{Escape(name)}' value.\");");
        sb.AppendLine();
        sb.AppendLine($"        public override void WriteAsPropertyName(global::System.Text.Json.Utf8JsonWriter writer, {enumType} value, global::System.Text.Json.JsonSerializerOptions options)");
        sb.AppendLine($"            => writer.WritePropertyName({codec}.FormatOrThrow(value));");
        sb.AppendLine("    }");
    }

    private static void EmitSpecializedParameter(StringBuilder sb, string name, string enumType)
    {
        var type = $"{name}Parameter";
        sb.AppendLine($"    /// <summary>Generated binding adapter for <see cref=\"{enumType}\"/> (spike #141); never part of a handler signature.</summary>");
        sb.AppendLine("    [global::System.ComponentModel.EditorBrowsable(global::System.ComponentModel.EditorBrowsableState.Never)]");
        sb.AppendLine($"    public readonly struct {type} : global::System.IParsable<{type}>");
        sb.AppendLine("    {");
        sb.AppendLine($"        public {type}({enumType} value) => Value = value;");
        sb.AppendLine($"        public {enumType} Value {{ get; }}");
        sb.AppendLine($"        public static bool TryParse([global::System.Diagnostics.CodeAnalysis.NotNullWhen(true)] string? s, global::System.IFormatProvider? provider, out {type} result)");
        sb.AppendLine("        {");
        sb.AppendLine($"            if ({name}Codec.TryParse(s, out var value)) {{ result = new {type}(value); return true; }}");
        sb.AppendLine("            result = default;");
        sb.AppendLine("            return false;");
        sb.AppendLine("        }");
        sb.AppendLine($"        public static {type} Parse(string s, global::System.IFormatProvider? provider)");
        sb.AppendLine($"            => TryParse(s, provider, out var result) ? result : throw new global::System.FormatException(\"'\" + s + \"' is not a valid '{Escape(name)}' value.\");");
        sb.AppendLine($"        public override string ToString() => {name}Codec.Format(Value) ?? Value.ToString();");
        sb.AppendLine("    }");
    }

    // ── Unions ───────────────────────────────────────────────────────────────────────────────

    /// <summary>
    /// Emits the classifier for a union with at least one generated enum case. Native classification
    /// cannot be used directly because a custom JsonConverter reports that it reads every JSON value
    /// type (JsonConverter.GetSupportedJsonValueTypes is internal).
    /// </summary>
    public static void EmitEnumUnionClassifier(
        StringBuilder sb,
        string unionName,
        SchemaUnionDefinition definition,
        IReadOnlyList<string> caseTypes)
    {
        var objectCases = new List<string>();
        var stringCases = new List<string>();
        var numberCases = new List<string>();
        var booleanCases = new List<string>();
        var enumCaseTypes = new List<string>();
        for (var i = 0; i < definition.Cases.Count; i++)
        {
            var unionCase = definition.Cases[i];
            var type = caseTypes[i];
            switch (unionCase.ScalarKind)
            {
                case null: objectCases.Add(type); break;
                case "enum":
                    stringCases.Add(type);
                    if (unionCase.EnumSchema is not null) enumCaseTypes.Add(type);
                    break;
                case "string": stringCases.Add(type); break;
                case "number": numberCases.Add(type); break;
                case "boolean": booleanCases.Add(type); break;
            }
        }

        sb.AppendLine($"/// <summary>Generated classifier for <see cref=\"{unionName}\"/> (spike #141).</summary>");
        sb.AppendLine($"public sealed class {unionName}JsonClassifier : global::System.Text.Json.Serialization.JsonTypeClassifierFactory<{unionName}>");
        sb.AppendLine("{");
        sb.AppendLine("    public override global::System.Text.Json.Serialization.JsonTypeClassifier CreateJsonClassifier(");
        sb.AppendLine("        global::System.Text.Json.Serialization.JsonTypeClassifierContext context,");
        sb.AppendLine("        global::System.Text.Json.JsonSerializerOptions options)");
        sb.AppendLine("    {");

        if (objectCases.Count > 1)
        {
            // Reuse the native structural classifier for objects: build it against a copy of the
            // options in which each generated enum case reads JSON strings only (built-in converter,
            // integers disallowed). Only classification sees the copy; values are still read with the
            // real options, i.e. with the generated codec converter.
            sb.AppendLine("        var classification = new global::System.Text.Json.JsonSerializerOptions(options);");
            foreach (var enumType in enumCaseTypes)
                sb.AppendLine($"        classification.Converters.Insert(0, new global::System.Text.Json.Serialization.JsonStringEnumConverter<{enumType}>(null, false));");
            sb.AppendLine("        classification.MakeReadOnly();");
            sb.AppendLine("        return new global::System.Text.Json.Serialization.JsonUnionTypeStructuralClassifier().CreateJsonClassifier(context, classification);");
        }
        else
        {
            // Same routing as native token classification, without the numeric-ordinal path.
            sb.AppendLine("        return static (ref global::System.Text.Json.Utf8JsonReader reader) => reader.TokenType switch");
            sb.AppendLine("        {");
            if (stringCases.Count == 1)
                sb.AppendLine($"            global::System.Text.Json.JsonTokenType.String => typeof({stringCases[0]}),");
            if (objectCases.Count == 1)
                sb.AppendLine($"            global::System.Text.Json.JsonTokenType.StartObject => typeof({objectCases[0]}),");
            if (numberCases.Count == 1)
                sb.AppendLine($"            global::System.Text.Json.JsonTokenType.Number => typeof({numberCases[0]}),");
            if (booleanCases.Count == 1)
                sb.AppendLine($"            global::System.Text.Json.JsonTokenType.True or global::System.Text.Json.JsonTokenType.False => typeof({booleanCases[0]}),");
            sb.AppendLine("            _ => null,");
            sb.AppendLine("        };");
        }

        sb.AppendLine("    }");
        sb.AppendLine("}");
        sb.AppendLine();
    }

    /// <summary>
    /// Alias fallback for discriminator values: after the exact authored mapping switch fails, the
    /// discriminator enum codecs are consulted so classifier and converter accept the same spellings.
    /// A spelling accepted by more than one case is rejected.
    /// </summary>
    public static void EmitDiscriminatorAliasFallback(
        StringBuilder sb,
        SchemaUnionDefinition definition,
        IReadOnlyList<string> caseTypes,
        string indent)
    {
        var property = definition.DiscriminatorPropertyName!;
        sb.AppendLine($"{indent}static global::System.Type? ResolveAlias(string? text)");
        sb.AppendLine($"{indent}{{");
        sb.AppendLine($"{indent}    global::System.Type? match = null;");
        foreach (var mapping in definition.DiscriminatorMappings)
        {
            var caseType = caseTypes[mapping.CaseIndex];
            // Spike limitation: only inline discriminator enums ({Case}{Property}) are resolved here.
            var enumType = caseType + TypeMapper.ToPascalCase(property);
            var member = EnumCodecModel.Create([mapping.Value]).Members[0].Member;
            sb.AppendLine($"{indent}    if ({ExperimentalEnumCodecs.CodecName(enumType)}.TryParse(text, out var v{mapping.CaseIndex}) && v{mapping.CaseIndex} == {enumType}.{member})");
            sb.AppendLine($"{indent}    {{");
            sb.AppendLine($"{indent}        if (match is not null && match != typeof({caseType})) return null;");
            sb.AppendLine($"{indent}        match = typeof({caseType});");
            sb.AppendLine($"{indent}    }}");
        }

        sb.AppendLine($"{indent}    return match;");
        sb.AppendLine($"{indent}}}");
    }

    [ThreadStatic] private static string? _currentNamespace;

    /// <summary>Contracts namespace of the document being generated (set by DtoGenerator).</summary>
    public static string CurrentNamespace
    {
        get => _currentNamespace ?? string.Empty;
        set => _currentNamespace = value;
    }

    private static string Literal(string value) => "\"" + Escape(value) + "\"";

    private static string Escape(string value)
    {
        var sb = new StringBuilder(value.Length + 4);
        foreach (var character in value)
        {
            switch (character)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': sb.Append("\\r"); break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (char.IsControl(character) || char.IsSurrogate(character))
                        sb.Append($"\\u{(int)character:x4}");
                    else
                        sb.Append(character);
                    break;
            }
        }

        return sb.ToString();
    }
}
