using YamlDotNet.RepresentationModel;

namespace PrototypeStudio.Core.Prototypes;

public enum PrototypeCategory
{
    Other,
    Clothing,
    Gun,
    Melee,
    Projectile,
    Item,
}

public sealed class PrototypeRecord
{
    public required string Id { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Suffix { get; init; }
    public string Kind { get; init; } = "entity";
    public bool Abstract { get; init; }
    public bool IsManaged { get; init; }
    public string? ManagedSource { get; init; }
    public required IReadOnlyList<string> Parents { get; init; }
    public required IReadOnlyDictionary<string, YamlMappingNode> Components { get; init; }
    public required string FilePath { get; init; }
    public required string RelativePath { get; init; }
    public int DocumentIndex { get; init; }
    public int EntityIndex { get; init; }
    public int Line { get; init; }
    public PrototypeCategory Category { get; set; }

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Id : Name;
    public string CategoryLabel => Category.ToString();
    public string ParentsLabel => Parents.Count == 0 ? "(none)" : string.Join(", ", Parents);
    public string ComponentLabel => string.Join(", ", Components.Keys);
    public bool IsClothing => Category == PrototypeCategory.Clothing;
    public bool IsGun => Category == PrototypeCategory.Gun;
    public bool IsMelee => Category == PrototypeCategory.Melee;
    public bool IsProjectile => Category == PrototypeCategory.Projectile;
    public bool IsItem => Category == PrototypeCategory.Item;
    public bool IsAbstract => Abstract;
    public string ManagedLabel => IsManaged
        ? string.IsNullOrWhiteSpace(ManagedSource)
            ? "Managed by Prototype Studio"
            : $"Managed by Prototype Studio · duplicated from {ManagedSource}"
        : string.Empty;

    public override string ToString() => $"{Id} ({CategoryLabel})";
}

public sealed class DuplicatePrototype
{
    public required string Id { get; init; }
    public required IReadOnlyList<PrototypeRecord> Records { get; init; }
}

public sealed class PrototypeScanResult
{
    public required IReadOnlyList<PrototypeRecord> Records { get; init; }
    public required IReadOnlyDictionary<string, PrototypeRecord> ById { get; init; }
    public required IReadOnlyList<DuplicatePrototype> Duplicates { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
    public required TimeSpan Elapsed { get; init; }

    public required IReadOnlyList<MarkingRecord> Markings { get; init; }
    public required IReadOnlyDictionary<string, MarkingRecord> MarkingsById { get; init; }
    public required IReadOnlyList<SpeciesRecord> Species { get; init; }
    public required IReadOnlyDictionary<string, SpeciesRecord> SpeciesById { get; init; }
    public required IReadOnlyDictionary<string, SpeciesBaseSpritesRecord> SpeciesBaseSprites { get; init; }
    public required IReadOnlyDictionary<string, HumanoidBaseSpriteRecord> HumanoidBaseSprites { get; init; }
}
