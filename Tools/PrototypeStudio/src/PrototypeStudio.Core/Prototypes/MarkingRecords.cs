using PrototypeStudio.Core.Assets;

namespace PrototypeStudio.Core.Prototypes;

public sealed class MarkingSpriteRecord
{
    public required string RsiPath { get; init; }
    public required string State { get; init; }
    public string? Layer { get; init; }

    public string Display => $"{RsiPath}:{State}";
}

public sealed class MarkingRecord
{
    public required string Id { get; init; }
    public required string BodyPart { get; init; }
    public required string Category { get; init; }
    public IReadOnlyList<string> SpeciesRestrictions { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> KindAllowance { get; init; } = Array.Empty<string>();
    public IReadOnlyList<MarkingSpriteRecord> Sprites { get; init; } = Array.Empty<MarkingSpriteRecord>();
    public IReadOnlyDictionary<string, string> Layering { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> ColorLinks { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> AltSprites { get; init; } = new Dictionary<string, string>();
    public MarkingSpriteRecord? BaseLayerSprite { get; init; }
    public bool Hidden { get; init; }
    public bool IsManaged { get; init; }
    public string? ManagedSource { get; init; }
    public string? Shader { get; init; }
    public required string FilePath { get; init; }
    public required string RelativePath { get; init; }
    public int DocumentIndex { get; init; }
    public int EntityIndex { get; init; }
    public int Line { get; init; }

    public string DisplayName => Id;
    public string ManagedLabel => IsManaged
        ? string.IsNullOrWhiteSpace(ManagedSource)
            ? "Managed by Prototype Studio"
            : $"Managed by Prototype Studio · cloned from {ManagedSource}"
        : string.Empty;
    public bool IsGenital => string.Equals(Category, "Genital", StringComparison.OrdinalIgnoreCase);
    public bool IsUndergarment =>
        string.Equals(Category, "UndergarmentTop", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(Category, "UndergarmentBottom", StringComparison.OrdinalIgnoreCase);

    public string RestrictionsLabel
    {
        get
        {
            if (SpeciesRestrictions.Count == 0 && KindAllowance.Count == 0)
                return "all species";

            var parts = new List<string>();
            if (SpeciesRestrictions.Count > 0)
                parts.Add(string.Join(", ", SpeciesRestrictions));
            if (KindAllowance.Count > 0)
                parts.Add("kinds: " + string.Join(", ", KindAllowance));
            return string.Join(" · ", parts);
        }
    }
}

public sealed class SpeciesRecord
{
    public required string Id { get; init; }
    public string? Name { get; init; }
    public string? SpriteSet { get; init; }
    public IReadOnlyList<string> Kind { get; init; } = Array.Empty<string>();
    public string? MarkingPoints { get; init; }
    public string? Prototype { get; init; }
    public string? DollPrototype { get; init; }
    public string? DefaultSkinTone { get; init; }
    public string? SkinColoration { get; init; }
    public string? DefaultLegStyle { get; init; }
    public required string FilePath { get; init; }
    public required string RelativePath { get; init; }
    public int Line { get; init; }

    public string DisplayName => Id;
}

public sealed class SpeciesBaseSpritesRecord
{
    public required string Id { get; init; }
    public IReadOnlyDictionary<string, string> Sprites { get; init; } = new Dictionary<string, string>();
    public required string FilePath { get; init; }
    public required string RelativePath { get; init; }
    public int Line { get; init; }
}

public sealed class HumanoidBaseSpriteRecord
{
    public required string Id { get; init; }
    public MarkingSpriteRecord? BaseSprite { get; init; }
    public bool MatchSkin { get; init; } = true;
    public bool AllowsMarkings { get; init; } = true;
    public float LayerAlpha { get; init; } = 1f;
    public IReadOnlyDictionary<string, string> AltSprites { get; init; } = new Dictionary<string, string>();
    public required string FilePath { get; init; }
    public required string RelativePath { get; init; }
    public int Line { get; init; }
}

public sealed class MarkingSelection
{
    public required string MarkingId { get; init; }
    public IReadOnlyList<RgbaColor> Colors { get; init; } = Array.Empty<RgbaColor>();
}

public sealed class CharacterReference
{
    public string? Name { get; init; }
    public string? SpeciesId { get; init; }
    public RgbaColor? SkinColor { get; init; }
    public string? LegStyle { get; init; }
    public IReadOnlyList<MarkingSelection> Markings { get; init; } = Array.Empty<MarkingSelection>();
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();

    public string Summary
    {
        get
        {
            var name = string.IsNullOrWhiteSpace(Name) ? "character" : Name;
            var species = string.IsNullOrWhiteSpace(SpeciesId) ? "unknown species" : SpeciesId;
            return $"{name} · {species} · {Markings.Count} marking(s)";
        }
    }
}
