namespace PrototypeStudio.Core.Prototypes;

public enum FieldEditorKind
{
    Text,
    Number,
    Boolean,
    Sequence,
}

public sealed class ComponentFieldDefinition
{
    public required string ComponentType { get; init; }
    public required string Field { get; init; }
    public required string Label { get; init; }
    public FieldEditorKind Kind { get; init; } = FieldEditorKind.Text;
    public string? Hint { get; init; }
}

public static class ComponentSchemaCatalog
{
    private static readonly ComponentFieldDefinition[] Definitions =
    {
        new() { ComponentType = "Clothing", Field = "slots", Label = "Slots (comma-separated flags)", Kind = FieldEditorKind.Sequence, Hint = "HEAD, OUTERCLOTHING, ..." },
        new() { ComponentType = "Clothing", Field = "equippedPrefix", Label = "Equipped prefix", Hint = "Prefix for equipped-* states" },
        new() { ComponentType = "Clothing", Field = "equippedState", Label = "Equipped state override" },
        new() { ComponentType = "Clothing", Field = "quickEquip", Label = "Quick equip", Kind = FieldEditorKind.Boolean },
        new() { ComponentType = "Item", Field = "size", Label = "Item size", Hint = "ItemSize prototype id" },
        new() { ComponentType = "Item", Field = "heldPrefix", Label = "Held prefix" },
        new() { ComponentType = "Gun", Field = "fireRate", Label = "Fire rate", Kind = FieldEditorKind.Number },
        new() { ComponentType = "Gun", Field = "angleIncrease", Label = "Angle increase", Kind = FieldEditorKind.Number },
        new() { ComponentType = "Gun", Field = "angleDecay", Label = "Angle decay", Kind = FieldEditorKind.Number },
        new() { ComponentType = "MeleeWeapon", Field = "range", Label = "Range", Kind = FieldEditorKind.Number },
        new() { ComponentType = "MeleeWeapon", Field = "angle", Label = "Arc angle", Kind = FieldEditorKind.Number },
        new() { ComponentType = "MeleeWeapon", Field = "wideAnimationRotation", Label = "Wide animation rotation", Kind = FieldEditorKind.Number },
        new() { ComponentType = "StaticPrice", Field = "price", Label = "Price", Kind = FieldEditorKind.Number },
        new() { ComponentType = "BallisticAmmoProvider", Field = "proto", Label = "Ammo prototype" },
        new() { ComponentType = "BallisticAmmoProvider", Field = "capacity", Label = "Capacity", Kind = FieldEditorKind.Number },
        new() { ComponentType = "BasicEntityAmmoProvider", Field = "proto", Label = "Ammo prototype" },
        new() { ComponentType = "BasicEntityAmmoProvider", Field = "capacity", Label = "Capacity", Kind = FieldEditorKind.Number },
        new() { ComponentType = "MagazineAmmoProvider", Field = "autoEject", Label = "Auto eject", Kind = FieldEditorKind.Boolean },
        new() { ComponentType = "ChamberMagazineAmmoProvider", Field = "autoCycle", Label = "Auto cycle", Kind = FieldEditorKind.Boolean },
        new() { ComponentType = "ChamberMagazineAmmoProvider", Field = "canRack", Label = "Can rack", Kind = FieldEditorKind.Boolean },
        new() { ComponentType = "ProjectileBatteryAmmoProvider", Field = "proto", Label = "Projectile prototype" },
        new() { ComponentType = "ProjectileBatteryAmmoProvider", Field = "fireCost", Label = "Fire cost", Kind = FieldEditorKind.Number },
        new() { ComponentType = "RevolverAmmoProvider", Field = "proto", Label = "Fill prototype" },
        new() { ComponentType = "RevolverAmmoProvider", Field = "capacity", Label = "Capacity", Kind = FieldEditorKind.Number },
        new() { ComponentType = "ContainerAmmoProvider", Field = "container", Label = "Container id" },
        new() { ComponentType = "HitscanBatteryAmmoProvider", Field = "proto", Label = "Hitscan prototype" },
        new() { ComponentType = "HitscanBatteryAmmoProvider", Field = "fireCost", Label = "Fire cost", Kind = FieldEditorKind.Number },
        new() { ComponentType = "BatteryAmmoProvider", Field = "proto", Label = "Ammo prototype" },
        new() { ComponentType = "BatteryAmmoProvider", Field = "fireCost", Label = "Fire cost", Kind = FieldEditorKind.Number },
        new() { ComponentType = "Projectile", Field = "impactEffect", Label = "Impact effect prototype" },
        new() { ComponentType = "Projectile", Field = "deleteOnCollide", Label = "Delete on collide", Kind = FieldEditorKind.Boolean },
        new() { ComponentType = "Projectile", Field = "ignoreResistances", Label = "Ignore resistances", Kind = FieldEditorKind.Boolean },
        new() { ComponentType = "Projectile", Field = "penetrationThreshold", Label = "Penetration threshold", Kind = FieldEditorKind.Number },
        new() { ComponentType = "ClothingSpeedModifier", Field = "walkModifier", Label = "Walk modifier", Kind = FieldEditorKind.Number },
        new() { ComponentType = "ClothingSpeedModifier", Field = "sprintModifier", Label = "Sprint modifier", Kind = FieldEditorKind.Number },
    };

    private static readonly Dictionary<string, int> ComponentOrder = Definitions
        .Select((definition, index) => (ComponentType: definition.ComponentType, Index: index))
        .GroupBy(pair => pair.ComponentType, StringComparer.Ordinal)
        .ToDictionary(group => group.Key, group => group.Min(pair => pair.Index), StringComparer.Ordinal);

    public static IReadOnlyList<ComponentFieldDefinition> GetFields(
        IReadOnlyDictionary<string, EffectiveComponent> components)
    {
        return Definitions
            .Where(definition => components.ContainsKey(definition.ComponentType))
            .OrderBy(definition => ComponentOrder[definition.ComponentType])
            .ThenBy(definition => definition.Label, StringComparer.Ordinal)
            .ToList();
    }
}

public sealed class ComponentScalarEdit
{
    public required string ComponentType { get; init; }
    public required string Field { get; init; }
    public string? Value { get; init; }
    public IReadOnlyList<string>? Values { get; init; }
    public bool CreateMissingComponent { get; init; } = true;
}
