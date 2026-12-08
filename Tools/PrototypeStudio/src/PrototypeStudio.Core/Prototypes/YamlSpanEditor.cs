using System.Text;
using YamlDotNet.Core;
using YamlDotNet.Core.Events;

namespace PrototypeStudio.Core.Prototypes;

public enum YamlSpanKind
{
    Scalar,
    Mapping,
    Sequence,
    Alias,
}

public sealed class YamlSpanEntry
{
    public required YamlSpanNode Key { get; init; }
    public required YamlSpanNode Value { get; init; }
    public required Mark Start { get; init; }
    public required Mark End { get; init; }
}

public sealed class YamlSpanNode
{
    public required YamlSpanKind Kind { get; init; }
    public required Mark Start { get; init; }
    public required Mark End { get; init; }
    public string? Value { get; init; }
    public bool IsQuoted { get; init; }
    public bool IsSingleQuoted { get; init; }
    public bool IsFlow { get; init; }
    public YamlSpanNode? Parent { get; init; }
    public List<YamlSpanNode> Items { get; init; } = new();
    public List<YamlSpanEntry> Entries { get; init; } = new();

    public YamlSpanNode? GetChild(string key)
    {
        for (var i = Entries.Count - 1; i >= 0; i--)
        {
            if (Entries[i].Key.Kind == YamlSpanKind.Scalar &&
                string.Equals(Entries[i].Key.Value, key, StringComparison.Ordinal))
            {
                return Entries[i].Value;
            }
        }

        return null;
    }

    public YamlSpanEntry? GetEntry(string key)
    {
        for (var i = Entries.Count - 1; i >= 0; i--)
        {
            if (Entries[i].Key.Kind == YamlSpanKind.Scalar &&
                string.Equals(Entries[i].Key.Value, key, StringComparison.Ordinal))
            {
                return Entries[i];
            }
        }

        return null;
    }

    public string? GetScalar(string key)
    {
        var child = GetChild(key);
        return child is { Kind: YamlSpanKind.Scalar } ? child.Value : null;
    }
}

public sealed class YamlSpanDocument
{
    private readonly List<int> _lineStarts = new();

    private YamlSpanDocument(string text, List<YamlSpanNode> documents)
    {
        Text = text;
        Documents = documents;
        _lineStarts.Add(0);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
                _lineStarts.Add(i + 1);
        }
    }

    public string Text { get; }
    public IReadOnlyList<YamlSpanNode> Documents { get; }

    public static YamlSpanDocument Parse(string text)
    {
        var scanner = new Scanner(new StringReader(text), skipComments: true);
        var parser = new Parser(scanner);
        var documents = new List<YamlSpanNode>();

        while (parser.MoveNext())
        {
            if (parser.Current is not DocumentStart)
                continue;

            if (!parser.MoveNext() || parser.Current is DocumentEnd)
                continue;

            var root = ParseNode(parser, null);
            documents.Add(root);
        }

        return new YamlSpanDocument(text, documents);
    }

    public YamlSpanNode? GetEntity(int documentIndex, int entityIndex)
    {
        if (documentIndex < 0 || documentIndex >= Documents.Count)
            return null;

        var root = Documents[documentIndex];
        if (root.Kind == YamlSpanKind.Mapping)
            return entityIndex == 0 ? root : null;

        if (root.Kind != YamlSpanKind.Sequence || entityIndex < 0 || entityIndex >= root.Items.Count)
            return null;

        return root.Items[entityIndex].Kind == YamlSpanKind.Mapping ? root.Items[entityIndex] : null;
    }

    /// <summary>
    /// Converts a YamlDotNet 1-based <see cref="Mark.Line"/> to a character offset.
    /// </summary>
    public int LineStart(long markLine)
    {
        var zeroBasedLine = (int)markLine - 1;
        if (zeroBasedLine < 0)
            return 0;
        if (zeroBasedLine >= _lineStarts.Count)
            return Text.Length;
        return _lineStarts[zeroBasedLine];
    }

    public int LineEnd(long markLine)
    {
        var start = LineStart(markLine);
        var newline = Text.IndexOf('\n', start);
        return newline < 0 ? Text.Length : newline;
    }

    public int InsertionAfterLine(long markLine)
    {
        var end = LineEnd(markLine);
        return end < Text.Length && Text[end] == '\n' ? end : Text.Length;
    }

    private static YamlSpanNode ParseNode(Parser parser, YamlSpanNode? parent)
    {
        switch (parser.Current)
        {
            case Scalar scalar:
                return new YamlSpanNode
                {
                    Kind = YamlSpanKind.Scalar,
                    Start = scalar.Start,
                    End = scalar.End,
                    Value = scalar.Value,
                    IsQuoted = scalar.Style is ScalarStyle.SingleQuoted or ScalarStyle.DoubleQuoted,
                    IsSingleQuoted = scalar.Style == ScalarStyle.SingleQuoted,
                    Parent = parent,
                };

            case MappingStart mappingStart:
            {
                var mapping = new YamlSpanNode
                {
                    Kind = YamlSpanKind.Mapping,
                    Start = mappingStart.Start,
                    End = mappingStart.End,
                    IsFlow = mappingStart.Style == MappingStyle.Flow,
                    Parent = parent,
                };

                while (parser.MoveNext())
                {
                    if (parser.Current is MappingEnd mappingEnd)
                    {
                        return new YamlSpanNode
                        {
                            Kind = YamlSpanKind.Mapping,
                            Start = mapping.Start,
                            End = mappingEnd.End,
                            IsFlow = mapping.IsFlow,
                            Parent = parent,
                            Items = mapping.Items,
                            Entries = mapping.Entries,
                        };
                    }

                    var key = ParseNode(parser, mapping);
                    if (!parser.MoveNext())
                        throw new YamlException("Unexpected end of YAML while reading a mapping value.");

                    var value = ParseNode(parser, mapping);
                    mapping.Entries.Add(new YamlSpanEntry
                    {
                        Key = key,
                        Value = value,
                        Start = key.Start,
                        End = value.End,
                    });
                }

                throw new YamlException("Unexpected end of YAML while reading a mapping.");
            }

            case SequenceStart sequenceStart:
            {
                var sequence = new YamlSpanNode
                {
                    Kind = YamlSpanKind.Sequence,
                    Start = sequenceStart.Start,
                    End = sequenceStart.End,
                    IsFlow = sequenceStart.Style == SequenceStyle.Flow,
                    Parent = parent,
                };

                while (parser.MoveNext())
                {
                    if (parser.Current is SequenceEnd sequenceEnd)
                    {
                        return new YamlSpanNode
                        {
                            Kind = YamlSpanKind.Sequence,
                            Start = sequence.Start,
                            End = sequenceEnd.End,
                            IsFlow = sequence.IsFlow,
                            Parent = parent,
                            Items = sequence.Items,
                            Entries = sequence.Entries,
                        };
                    }

                    sequence.Items.Add(ParseNode(parser, sequence));
                }

                throw new YamlException("Unexpected end of YAML while reading a sequence.");
            }

            case AnchorAlias alias:
                return new YamlSpanNode
                {
                    Kind = YamlSpanKind.Alias,
                    Start = alias.Start,
                    End = alias.End,
                    Value = alias.Value.Value,
                    Parent = parent,
                };

            default:
                throw new YamlException($"Unexpected YAML event {parser.Current?.GetType().Name ?? "<null>"}.");
        }
    }
}

public sealed record TextEdit(int Start, int Length, string Replacement);

public sealed class PatchResult
{
    public string? Text { get; init; }
    public string? Error { get; init; }
    public bool Changed => Text != null;

    public static PatchResult Success(string text) => new() { Text = text };
    public static PatchResult Fail(string error) => new() { Error = error };
}

public static class YamlPatcher
{
    public static PatchResult SetTopLevelScalar(
        string text,
        int documentIndex,
        int entityIndex,
        string field,
        string? value,
        string newLine)
    {
        var document = YamlSpanDocument.Parse(text);
        var entity = document.GetEntity(documentIndex, entityIndex);
        if (entity == null)
            return PatchResult.Fail("Could not find the selected entity in the YAML file.");

        if (entity.Kind != YamlSpanKind.Mapping || entity.IsFlow)
            return PatchResult.Fail("This prototype uses flow-style YAML and cannot be edited safely in the form.");

        if (value == null)
        {
            var entry = entity.GetEntry(field);
            if (entry == null)
                return PatchResult.Success(text);

            return RemoveEntry(text, document, entry);
        }

        return SetScalarInMapping(text, document, entity, field, value, newLine);
    }

    public static PatchResult SetComponentScalar(
        string text,
        int documentIndex,
        int entityIndex,
        string componentType,
        string field,
        string? value,
        string newLine,
        bool createMissingComponent)
    {
        var document = YamlSpanDocument.Parse(text);
        var entity = document.GetEntity(documentIndex, entityIndex);
        if (entity == null)
            return PatchResult.Fail("Could not find the selected entity in the YAML file.");

        var componentsEntry = entity.GetEntry("components");
        if (componentsEntry == null)
            return PatchResult.Fail("This prototype has no components block.");

        if (componentsEntry.Value.Kind != YamlSpanKind.Sequence || componentsEntry.Value.IsFlow)
            return PatchResult.Fail("This prototype uses flow-style components and cannot be edited safely in the form.");

        var components = componentsEntry.Value;
        YamlSpanNode? component = null;
        foreach (var item in components.Items)
        {
            if (item.Kind == YamlSpanKind.Mapping &&
                string.Equals(item.GetScalar("type"), componentType, StringComparison.Ordinal))
            {
                component = item;
                break;
            }
        }

        if (component == null)
        {
            if (!createMissingComponent)
                return PatchResult.Fail($"The prototype has no '{componentType}' component.");

            return AddComponent(text, document, components, componentType, field, value, newLine);
        }

        if (value == null)
        {
            var entry = component.GetEntry(field);
            return entry == null ? PatchResult.Success(text) : RemoveEntry(text, document, entry);
        }

        if (component.IsFlow && component.GetEntry(field) == null)
            return PatchResult.Fail("This component uses flow-style YAML; edit it in the YAML tab.");

        return SetScalarInMapping(text, document, component, field, value, newLine, allowTypedScalars: true);
    }

    public static PatchResult SetComponentSequence(
        string text,
        int documentIndex,
        int entityIndex,
        string componentType,
        string field,
        IReadOnlyList<string> values,
        string newLine,
        bool createMissingComponent)
    {
        if (values.Count == 0)
            return PatchResult.Fail("An empty sequence is not supported here; edit the YAML directly.");

        var document = YamlSpanDocument.Parse(text);
        var entity = document.GetEntity(documentIndex, entityIndex);
        if (entity == null)
            return PatchResult.Fail("Could not find the selected entity in the YAML file.");

        var componentsEntry = entity.GetEntry("components");
        if (componentsEntry == null)
            return PatchResult.Fail("This prototype has no components block.");

        if (componentsEntry.Value.Kind != YamlSpanKind.Sequence || componentsEntry.Value.IsFlow)
            return PatchResult.Fail("This prototype uses flow-style components and cannot be edited safely in the form.");

        var components = componentsEntry.Value;
        YamlSpanNode? component = null;
        foreach (var item in components.Items)
        {
            if (item.Kind == YamlSpanKind.Mapping &&
                string.Equals(item.GetScalar("type"), componentType, StringComparison.Ordinal))
            {
                component = item;
                break;
            }
        }

        if (component == null)
        {
            if (!createMissingComponent)
                return PatchResult.Fail($"The prototype has no '{componentType}' component.");

            return AddComponentSequence(text, document, components, componentType, field, values, newLine);
        }

        var entry = component.GetEntry(field);
        if (entry == null)
            return InsertSequenceField(text, document, component, field, values, newLine);

        if (entry.Value.Kind == YamlSpanKind.Scalar || entry.Value.IsFlow)
        {
            return PatchResult.Success(Apply(
                text,
                new TextEdit(
                    (int)entry.Value.Start.Index,
                    (int)(entry.Value.End.Index - entry.Value.Start.Index),
                    FormatFlowSequence(values))));
        }

        if (entry.Value.Kind != YamlSpanKind.Sequence)
            return PatchResult.Fail($"'{field}' is not a sequence value.");

        var sequence = entry.Value;
        if (sequence.Items.Count == 0)
            return PatchResult.Fail($"'{field}' is an empty sequence; edit it in the YAML tab.");

        var indent = Math.Max(0, (int)sequence.Start.Column - 1);
        var start = document.LineStart(sequence.Start.Line);
        var end = document.LineEnd(sequence.Items[^1].End.Line);
        var replacement = string.Join(
            newLine,
            values.Select(value => new string(' ', indent) + "- " + FormatScalar(value, null)));

        return PatchResult.Success(text[..start] + replacement + text[end..]);
    }

    private static PatchResult AddComponentSequence(
        string text,
        YamlSpanDocument document,
        YamlSpanNode components,
        string componentType,
        string field,
        IReadOnlyList<string> values,
        string newLine)
    {
        var itemIndent = Math.Max(0, (int)components.Start.Column - 1);
        var fieldIndent = itemIndent + 2;
        var lastLine = components.Start.Line;
        if (components.Items.Count > 0)
        {
            var lastItem = components.Items[^1];
            lastLine = lastItem.Entries.Count > 0
                ? lastItem.Entries.Max(entry => entry.Value.End.Line)
                : lastItem.Start.Line;
        }

        var insertAt = document.InsertionAfterLine(lastLine);
        var builder = new StringBuilder();
        builder.Append(newLine);
        builder.Append(' ', itemIndent).Append("- type: ").Append(componentType);
        builder.Append(newLine);
        builder.Append(' ', fieldIndent).Append(field).Append(':');
        foreach (var value in values)
        {
            builder.Append(newLine);
            builder.Append(' ', fieldIndent).Append("- ").Append(FormatScalar(value, null));
        }

        return PatchResult.Success(text.Insert(insertAt, builder.ToString()));
    }

    private static PatchResult InsertSequenceField(
        string text,
        YamlSpanDocument document,
        YamlSpanNode component,
        string field,
        IReadOnlyList<string> values,
        string newLine)
    {
        var anchor = component.GetEntry("type") ?? component.Entries.LastOrDefault();
        if (anchor == null)
            return PatchResult.Fail($"Could not find a place to insert '{field}'.");

        var line = document.LineEnd(anchor.Value.End.Line);
        var indent = Math.Max(0, (int)component.Start.Column - 1);
        var builder = new StringBuilder();
        builder.Append(newLine);
        builder.Append(' ', indent).Append(field).Append(':');
        foreach (var value in values)
        {
            builder.Append(newLine);
            builder.Append(' ', indent).Append("- ").Append(FormatScalar(value, null));
        }

        return PatchResult.Success(text.Insert(line, builder.ToString()));
    }

    private static string FormatFlowSequence(IReadOnlyList<string> values)
    {
        return "[" + string.Join(", ", values.Select(value => FormatScalar(value, null))) + "]";
    }

    private static PatchResult SetScalarInMapping(
        string text,
        YamlSpanDocument document,
        YamlSpanNode mapping,
        string field,
        string value,
        string newLine,
        bool allowTypedScalars = false)
    {
        var entry = mapping.GetEntry(field);
        if (entry != null)
        {
            if (entry.Value.Kind != YamlSpanKind.Scalar)
                return PatchResult.Fail($"'{field}' is not a scalar value.");

            var replacement = FormatScalar(value, entry.Value, allowTypedScalars);
            return PatchResult.Success(Apply(
                text,
                new TextEdit((int)entry.Value.Start.Index, (int)(entry.Value.End.Index - entry.Value.Start.Index), replacement)));
        }

        var anchor = mapping.GetEntry("id") ?? mapping.GetEntry("type") ?? mapping.Entries.LastOrDefault();
        if (anchor == null)
            return PatchResult.Fail($"Could not find a place to insert '{field}'.");

        var line = document.LineEnd(anchor.Value.End.Line);
        var indent = new string(' ', Math.Max(0, (int)mapping.Start.Column - 1));
        var insertion = newLine + indent + field + ": " + FormatScalar(value, null, allowTypedScalars);
        return PatchResult.Success(text.Insert(line, insertion));
    }

    private static PatchResult AddComponent(
        string text,
        YamlSpanDocument document,
        YamlSpanNode components,
        string componentType,
        string field,
        string? value,
        string newLine)
    {
        var itemIndent = Math.Max(0, (int)components.Start.Column - 1);
        var fieldIndent = itemIndent + 2;
        var lastLine = components.Start.Line;
        if (components.Items.Count > 0)
        {
            var lastItem = components.Items[^1];
            lastLine = lastItem.Entries.Count > 0
                ? lastItem.Entries.Max(entry => entry.Value.End.Line)
                : lastItem.Start.Line;
        }

        var insertAt = document.InsertionAfterLine(lastLine);

        var builder = new StringBuilder();
        builder.Append(newLine);
        builder.Append(' ', itemIndent);
        builder.Append("- type: ").Append(componentType);
        if (value != null)
        {
            builder.Append(newLine);
            builder.Append(' ', fieldIndent);
            builder.Append(field).Append(": ").Append(FormatScalar(value, null, allowTypedScalars: true));
        }

        return PatchResult.Success(text.Insert(insertAt, builder.ToString()));
    }

    private static PatchResult RemoveEntry(string text, YamlSpanDocument document, YamlSpanEntry entry)
    {
        var startLine = (int)entry.Key.Start.Line;
        var endLine = (int)entry.Value.End.Line;
        var start = document.LineStart(startLine);
        var end = document.LineEnd(endLine);
        if (end < text.Length && text[end] == '\n')
            end++;

        // Do not eat the next line's indentation/comment if the value spans to the line end.
        return PatchResult.Success(text.Remove(start, end - start));
    }

    private static string Apply(string text, TextEdit edit)
    {
        return text[..edit.Start] + edit.Replacement + text[(edit.Start + edit.Length)..];
    }

    public static string FormatScalar(string value, YamlSpanNode? existing, bool allowTypedScalars = false)
    {
        if (existing is { IsQuoted: true })
        {
            // Match the existing quotation style where possible.
            if (existing.IsSingleQuoted)
                return "'" + value.Replace("'", "''") + "'";

            return DoubleQuote(value);
        }

        if (allowTypedScalars && (IsSimpleNumber(value) ||
                                  string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(value, "false", StringComparison.OrdinalIgnoreCase)))
            return value.ToLowerInvariant();

        return IsPlainSafe(value) ? value : DoubleQuote(value);
    }

    private static bool IsSimpleNumber(string value)
    {
        return double.TryParse(value, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _);
    }

    private static string DoubleQuote(string value)
    {
        var builder = new StringBuilder(value.Length + 2);
        builder.Append('"');
        foreach (var character in value)
        {
            switch (character)
            {
                case '\\':
                    builder.Append("\\\\");
                    break;
                case '"':
                    builder.Append("\\\"");
                    break;
                case '\n':
                    builder.Append("\\n");
                    break;
                case '\r':
                    builder.Append("\\r");
                    break;
                case '\t':
                    builder.Append("\\t");
                    break;
                default:
                    if (character < 0x20)
                        builder.Append("\\u").Append(((int)character).ToString("x4"));
                    else
                        builder.Append(character);
                    break;
            }
        }

        builder.Append('"');
        return builder.ToString();
    }

    private static bool IsPlainSafe(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return false;
        if (!string.Equals(value, value.Trim(), StringComparison.Ordinal))
            return false;
        if (value.Contains('\n') || value.Contains('\r') || value.Contains('\t'))
            return false;
        if (value[0] is '-' or '?' or ':' or ',' or '[' or ']' or '{' or '}' or '#' or '&' or '*' or '!' or '|' or '>' or '\'' or '"' or '%' or '@' or '`')
            return false;
        if (value.Contains(": ", StringComparison.Ordinal) || value.Contains(" #", StringComparison.Ordinal))
            return false;
        if (value.Contains('[') || value.Contains(']') || value.Contains('{') || value.Contains('}') || value.Contains(','))
            return false;

        return value.ToLowerInvariant() switch
        {
            "true" or "false" or "null" or "~" or "yes" or "no" or "on" or "off" => false,
            _ => !double.TryParse(value, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out _),
        };
    }
}
