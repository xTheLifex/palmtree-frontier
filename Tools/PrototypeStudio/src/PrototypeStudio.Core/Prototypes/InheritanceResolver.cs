using YamlDotNet.RepresentationModel;

namespace PrototypeStudio.Core.Prototypes;

public sealed class EffectiveComponent
{
    public required string Type { get; init; }
    public required string DefiningPrototypeId { get; init; }
    public Dictionary<string, YamlNode> Fields { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, string> FieldSources { get; } = new(StringComparer.Ordinal);

    public string? GetScalar(string field)
    {
        return Fields.TryGetValue(field, out var node) && node is YamlScalarNode scalar
            ? scalar.Value
            : null;
    }

    public YamlMappingNode? GetMapping(string field)
    {
        return Fields.TryGetValue(field, out var node) ? node as YamlMappingNode : null;
    }

    public YamlSequenceNode? GetSequence(string field)
    {
        return Fields.TryGetValue(field, out var node) ? node as YamlSequenceNode : null;
    }
}

public sealed class InheritanceResolver
{
    private readonly PrototypeScanResult _scan;

    public InheritanceResolver(PrototypeScanResult scan)
    {
        _scan = scan;
    }

    public IReadOnlyList<PrototypeRecord> ResolveChain(PrototypeRecord record)
    {
        var result = new List<PrototypeRecord>();
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);

        void AddParents(PrototypeRecord current)
        {
            foreach (var parentId in current.Parents)
            {
                if (!_scan.ById.TryGetValue(parentId, out var parent))
                    continue;

                if (!visited.Add(parent.Id) || !visiting.Add(parent.Id))
                    continue;

                AddParents(parent);
                visiting.Remove(parent.Id);
                result.Add(parent);
            }
        }

        AddParents(record);
        result.Add(record);
        return result;
    }

    public IReadOnlyDictionary<string, EffectiveComponent> ResolveComponents(PrototypeRecord record)
    {
        var result = new Dictionary<string, EffectiveComponent>(StringComparer.Ordinal);
        foreach (var current in ResolveChain(record))
        {
            foreach (var (type, mapping) in current.Components)
            {
                if (!result.TryGetValue(type, out var component))
                {
                    component = new EffectiveComponent
                    {
                        Type = type,
                        DefiningPrototypeId = current.Id,
                    };
                    result[type] = component;
                }

                foreach (var (keyNode, valueNode) in mapping.Children)
                {
                    if (keyNode is not YamlScalarNode key || string.IsNullOrWhiteSpace(key.Value))
                        continue;

                    if (string.Equals(key.Value, "type", StringComparison.Ordinal))
                        continue;

                    component.Fields[key.Value] = valueNode;
                    component.FieldSources[key.Value] = current.Id;
                }
            }
        }

        return result;
    }

    public EffectiveComponent? GetComponent(PrototypeRecord record, string componentType)
    {
        return ResolveComponents(record).TryGetValue(componentType, out var component) ? component : null;
    }

    public IReadOnlyList<string> GetMissingParents(PrototypeRecord record)
    {
        return record.Parents
            .Where(parent => !_scan.ById.ContainsKey(parent))
            .ToList();
    }
}
