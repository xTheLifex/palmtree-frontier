using System.Diagnostics;
using PrototypeStudio.Core.Workspace;
using YamlDotNet.RepresentationModel;

namespace PrototypeStudio.Core.Prototypes;

public static class PrototypeScanner
{
    private static readonly HashSet<string> ApparelSlots = new(StringComparer.OrdinalIgnoreCase)
    {
        "HEAD",
        "EYES",
        "EARS",
        "MASK",
        "OUTERCLOTHING",
        "INNERCLOTHING",
        "NECK",
        "GLOVES",
        "FEET",
    };

    public static PrototypeScanResult Scan(
        WorkspaceInfo workspace,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        var records = new List<PrototypeRecord>();
        var warnings = new List<string>();
        var files = Directory.EnumerateFiles(workspace.PrototypesPath, "*.yml", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(workspace.PrototypesPath, "*.yaml", SearchOption.AllDirectories))
            .OrderBy(path => path, StringComparer.Ordinal)
            .ToList();

        var index = 0;
        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            index++;
            if (index % 250 == 0)
                progress?.Report($"Scanning prototypes... {index}/{files.Count}");

            try
            {
                var text = File.ReadAllText(file);
                var lines = text.Split('\n');
                var stream = new YamlStream();
                stream.Load(new StringReader(text));

                var relativePath = Path.GetRelativePath(workspace.RootPath, file).Replace('\\', '/');
                for (var documentIndex = 0; documentIndex < stream.Documents.Count; documentIndex++)
                {
                    var document = stream.Documents[documentIndex];
                    var root = document.RootNode;
                    if (root is YamlMappingNode single)
                    {
                        AddEntity(single, documentIndex, 0);
                        continue;
                    }

                    if (root is not YamlSequenceNode sequence)
                        continue;

                    for (var entityIndex = 0; entityIndex < sequence.Children.Count; entityIndex++)
                    {
                        if (sequence.Children[entityIndex] is YamlMappingNode mapping)
                            AddEntity(mapping, documentIndex, entityIndex);
                    }
                }

                void AddEntity(YamlMappingNode mapping, int documentIndex, int entityIndex)
                {
                    if (!string.Equals(GetScalar(mapping, "type"), "entity", StringComparison.Ordinal))
                        return;

                    var id = GetScalar(mapping, "id");
                    if (string.IsNullOrWhiteSpace(id))
                    {
                        warnings.Add($"{relativePath}:{(int)mapping.Start.Line}: entity prototype without an id");
                        return;
                    }

                    var parents = GetParents(mapping);
                    var components = GetComponents(mapping);
                    var abstractValue = string.Equals(GetScalar(mapping, "abstract"), "true", StringComparison.OrdinalIgnoreCase);
                    var management = FindManagement(lines, (int)mapping.Start.Line);

                    records.Add(new PrototypeRecord
                    {
                        Id = id,
                        Name = GetScalar(mapping, "name"),
                        Description = GetScalar(mapping, "description"),
                        Suffix = GetScalar(mapping, "suffix"),
                        Abstract = abstractValue,
                        IsManaged = management.Managed,
                        ManagedSource = management.Source,
                        Parents = parents,
                        Components = components,
                        FilePath = file,
                        RelativePath = relativePath,
                        DocumentIndex = documentIndex,
                        EntityIndex = entityIndex,
                        Line = (int)mapping.Start.Line,
                        Category = PrototypeCategory.Other,
                    });
                }
            }
            catch (Exception ex)
            {
                warnings.Add($"{Path.GetRelativePath(workspace.RootPath, file)}: {ex.Message}");
            }
        }

        var byId = new Dictionary<string, PrototypeRecord>(StringComparer.Ordinal);
        var duplicates = records
            .GroupBy(record => record.Id, StringComparer.Ordinal)
            .Where(group => group.Count() > 1)
            .Select(group => new DuplicatePrototype
            {
                Id = group.Key,
                Records = group.ToList(),
            })
            .ToList();

        foreach (var record in records)
        {
            if (!byId.ContainsKey(record.Id))
                byId[record.Id] = record;
        }

        // Categories must include inherited components: many guns/melee items only
        // declare Sprite/Item directly and inherit the actual behaviour.
        var categoryCache = new Dictionary<string, PrototypeCategory>(StringComparer.Ordinal);
        foreach (var record in records)
            record.Category = ResolveCategory(record);

        PrototypeCategory ResolveCategory(PrototypeRecord record)
        {
            if (categoryCache.TryGetValue(record.Id, out var cached))
                return cached;

            var componentTypes = new HashSet<string>(record.Components.Keys, StringComparer.Ordinal);
            foreach (var parentId in record.Parents)
            {
                if (byId.TryGetValue(parentId, out var parent))
                    componentTypes.UnionWith(GetInheritedComponentTypes(parent, new HashSet<string>(StringComparer.Ordinal)));
            }

            var clothingSlots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            CollectClothingSlots(record, new HashSet<string>(StringComparer.Ordinal), clothingSlots);

            var category = Categorize(componentTypes, clothingSlots);
            categoryCache[record.Id] = category;
            return category;
        }

        void CollectClothingSlots(PrototypeRecord record, HashSet<string> visited, HashSet<string> slots)
        {
            if (!visited.Add(record.Id))
                return;

            if (record.Components.TryGetValue("Clothing", out var clothing) &&
                TryGetChild(clothing, "slots", out var slotsNode))
            {
                if (slotsNode is YamlScalarNode scalarSlot && !string.IsNullOrWhiteSpace(scalarSlot.Value))
                    slots.Add(scalarSlot.Value.ToUpperInvariant());
                else if (slotsNode is YamlSequenceNode slotSequence)
                {
                    foreach (var slot in slotSequence.Children.OfType<YamlScalarNode>())
                    {
                        if (!string.IsNullOrWhiteSpace(slot.Value))
                            slots.Add(slot.Value.ToUpperInvariant());
                    }
                }
            }

            foreach (var parentId in record.Parents)
            {
                if (byId.TryGetValue(parentId, out var parent))
                    CollectClothingSlots(parent, visited, slots);
            }
        }

        HashSet<string> GetInheritedComponentTypes(PrototypeRecord record, HashSet<string> visited)
        {
            var result = new HashSet<string>(record.Components.Keys, StringComparer.Ordinal);
            if (!visited.Add(record.Id))
                return result;

            foreach (var parentId in record.Parents)
            {
                if (byId.TryGetValue(parentId, out var parent))
                    result.UnionWith(GetInheritedComponentTypes(parent, visited));
            }

            return result;
        }

        stopwatch.Stop();
        progress?.Report($"Loaded {records.Count} entity prototypes from {files.Count} files.");
        return new PrototypeScanResult
        {
            Records = records,
            ById = byId,
            Duplicates = duplicates,
            Warnings = warnings,
            Elapsed = stopwatch.Elapsed,
        };
    }

    private static List<string> GetParents(YamlMappingNode mapping)
    {
        if (!TryGetChild(mapping, "parent", out var node))
            return new List<string>();

        if (node is YamlScalarNode scalar)
            return string.IsNullOrWhiteSpace(scalar.Value) ? new List<string>() : new List<string> { scalar.Value };

        if (node is YamlSequenceNode sequence)
        {
            return sequence.Children
                .OfType<YamlScalarNode>()
                .Select(child => child.Value)
                .Where(value => !string.IsNullOrWhiteSpace(value))
                .Select(value => value!)
                .ToList();
        }

        return new List<string>();
    }

    private static Dictionary<string, YamlMappingNode> GetComponents(YamlMappingNode mapping)
    {
        var result = new Dictionary<string, YamlMappingNode>(StringComparer.Ordinal);
        if (!TryGetChild(mapping, "components", out var node) || node is not YamlSequenceNode sequence)
            return result;

        foreach (var child in sequence.Children.OfType<YamlMappingNode>())
        {
            var type = GetScalar(child, "type");
            if (string.IsNullOrWhiteSpace(type))
                continue;

            result[type] = child;
        }

        return result;
    }

    private static PrototypeCategory Categorize(IReadOnlySet<string> components, IReadOnlySet<string> clothingSlots)
    {
        // Weapons come first: many energy pistols inherit a Clothing component
        // so they can be worn on a belt, but they are still guns, not clothes.
        if (components.Contains("Gun"))
            return PrototypeCategory.Gun;
        if (components.Contains("MeleeWeapon") && components.Contains("Item"))
            return PrototypeCategory.Melee;
        if (components.Contains("Projectile"))
            return PrototypeCategory.Projectile;

        // A Clothing component is also used by grenades, pouches and backpacks
        // for belt/back storage. Only real apparel slots count as clothes.
        if (components.Contains("Clothing") &&
            components.Contains("Item") &&
            clothingSlots.Overlaps(ApparelSlots))
        {
            return PrototypeCategory.Clothing;
        }

        if (components.Contains("Item"))
            return PrototypeCategory.Item;
        return PrototypeCategory.Other;
    }

    private static (bool Managed, string? Source) FindManagement(string[] lines, int entityLine)
    {
        var index = entityLine - 2;
        var managed = false;
        string? source = null;

        while (index >= 0)
        {
            var line = lines[index].Trim();
            if (line.Length == 0)
                break;

            if (!line.StartsWith("#", StringComparison.Ordinal))
                break;

            if (string.Equals(line, "# prototype-studio: managed", StringComparison.OrdinalIgnoreCase))
                managed = true;
            else if (line.StartsWith("# prototype-studio-source:", StringComparison.OrdinalIgnoreCase))
                source = line["# prototype-studio-source:".Length..].Trim();

            index--;
        }

        return (managed, string.IsNullOrWhiteSpace(source) ? null : source);
    }

    private static string? GetScalar(YamlMappingNode mapping, string key)
    {
        return TryGetChild(mapping, key, out var node) && node is YamlScalarNode scalar
            ? scalar.Value
            : null;
    }

    public static bool TryGetChild(YamlMappingNode mapping, string key, out YamlNode node)
    {
        foreach (var (childKey, childValue) in mapping.Children)
        {
            if (childKey is YamlScalarNode scalar &&
                string.Equals(scalar.Value, key, StringComparison.Ordinal))
            {
                node = childValue;
                return true;
            }
        }

        node = null!;
        return false;
    }
}
