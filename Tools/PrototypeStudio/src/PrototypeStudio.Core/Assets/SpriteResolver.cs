using PrototypeStudio.Core.Prototypes;
using PrototypeStudio.Core.Workspace;
using YamlDotNet.RepresentationModel;

namespace PrototypeStudio.Core.Assets;

public sealed class SpriteReference
{
    public required string ComponentType { get; init; }
    public required string Origin { get; init; }
    public string? RsiPath { get; init; }
    public required string State { get; init; }
    public string? Slot { get; init; }
    public bool IsDerived { get; init; }
    public string? Note { get; init; }
    public string? RsiDirectory { get; init; }
    public string? PngPath { get; init; }
    public bool RsiExists { get; init; }
    public bool StateExists { get; init; }
    public bool PngExists { get; init; }
    public bool DimensionsValid { get; init; }
    public bool HasExplicitRsiPath { get; init; }

    public string Status
    {
        get
        {
            if (RsiPath == null)
                return "No RSI path";
            if (!RsiExists)
                return "RSI not found";
            if (!StateExists)
                return "State missing";
            if (!PngExists)
                return "PNG missing";
            if (!DimensionsValid)
                return "Bad RSI dimensions";
            return "OK";
        }
    }

    public bool IsOk => RsiExists && StateExists && PngExists && DimensionsValid;
}

public static class ClothingStateMap
{
    private static readonly Dictionary<string, string> LegacySlotMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "head", "HELMET" },
        { "eyes", "EYES" },
        { "ears", "EARS" },
        { "mask", "MASK" },
        { "outerClothing", "OUTERCLOTHING" },
        { "jumpsuit", "INNERCLOTHING" },
        { "neck", "NECK" },
        { "back", "BACKPACK" },
        { "belt", "BELT" },
        { "gloves", "HAND" },
        { "shoes", "FEET" },
        { "id", "IDCARD" },
        { "pocket1", "POCKET1" },
        { "pocket2", "POCKET2" },
        { "suitstorage", "SUITSTORAGE" },
        { "wallet", "WALLET" },
    };

    // ClothingComponent.Slots is a SlotFlags enum, so YAML commonly uses HEAD/OUTERCLOTHING.
    // ClothingVisuals keys and ClientClothingSystem use inventory slot names instead.
    private static readonly Dictionary<string, string> SlotFlagMap = new(StringComparer.OrdinalIgnoreCase)
    {
        { "HEAD", "head" },
        { "EYES", "eyes" },
        { "EARS", "ears" },
        { "MASK", "mask" },
        { "OUTERCLOTHING", "outerClothing" },
        { "INNERCLOTHING", "jumpsuit" },
        { "NECK", "neck" },
        { "BACK", "back" },
        { "BELT", "belt" },
        { "GLOVES", "gloves" },
        { "IDCARD", "id" },
        { "FEET", "shoes" },
        { "SUITSTORAGE", "suitstorage" },
        { "POCKET", "pocket1" },
        { "WALLET", "wallet" },
    };

    public static string NormalizeSlot(string slot)
    {
        if (LegacySlotMap.ContainsKey(slot))
            return slot;

        return SlotFlagMap.TryGetValue(slot, out var mapped) ? mapped : slot;
    }

    public static string? LegacySlot(string slot) =>
        LegacySlotMap.TryGetValue(NormalizeSlot(slot), out var value) ? value : null;

    public static string GetEquippedState(string slot, string? prefix, string? equippedState)
    {
        if (!string.IsNullOrWhiteSpace(equippedState))
            return equippedState;

        var normalized = NormalizeSlot(slot);
        var legacy = LegacySlot(normalized) ?? normalized.ToUpperInvariant();
        var state = $"equipped-{legacy}";
        return string.IsNullOrWhiteSpace(prefix) ? state : $"{prefix}-{state}";
    }
}

public sealed class SpriteResolver
{
    private readonly WorkspaceInfo _workspace;
    private readonly InheritanceResolver _inheritance;

    public SpriteResolver(WorkspaceInfo workspace, InheritanceResolver inheritance)
    {
        _workspace = workspace;
        _inheritance = inheritance;
    }

    public IReadOnlyList<SpriteReference> Resolve(PrototypeRecord record)
    {
        var components = _inheritance.ResolveComponents(record);
        var result = new List<SpriteReference>();

        components.TryGetValue("Sprite", out var sprite);
        components.TryGetValue("Clothing", out var clothing);
        components.TryGetValue("Item", out var item);

        var spriteBasePath = sprite?.GetScalar("sprite");
        var spriteBaseState = sprite?.GetScalar("state") ?? "icon";
        var clothingBasePath = clothing?.GetScalar("sprite") ?? spriteBasePath;
        var itemBasePath = item?.GetScalar("sprite") ?? spriteBasePath;

        if (sprite != null)
        {
            Add("Sprite", "Sprite.sprite", spriteBasePath, spriteBaseState, null, false, null);

            if (sprite.Fields.TryGetValue("layers", out var layersNode) && layersNode is YamlSequenceNode layers)
            {
                for (var i = 0; i < layers.Children.Count; i++)
                {
                    if (layers.Children[i] is not YamlMappingNode layer)
                        continue;

                    var layerPath = GetScalar(layer, "sprite") ?? spriteBasePath;
                    var layerState = GetScalar(layer, "state") ?? spriteBaseState;
                    var note = string.Equals(GetScalar(layer, "visible"), "false", StringComparison.OrdinalIgnoreCase)
                        ? "hidden layer"
                        : null;
                    Add(
                        "Sprite",
                        $"Sprite.layers[{i}]",
                        layerPath,
                        layerState,
                        null,
                        false,
                        note,
                        hasExplicitPath: GetScalar(layer, "sprite") != null);
                }
            }
        }

        if (clothing != null)
        {
            var explicitSlots = new HashSet<string>(StringComparer.Ordinal);
            if (clothing.Fields.TryGetValue("clothingVisuals", out var visualsNode) &&
                visualsNode is YamlMappingNode visuals)
            {
                foreach (var (keyNode, valueNode) in visuals.Children)
                {
                    if (keyNode is not YamlScalarNode key || string.IsNullOrWhiteSpace(key.Value))
                        continue;

                    var slot = key.Value;
                    var baseSlot = slot.Contains('-')
                        ? slot[..slot.IndexOf('-')]
                        : slot;
                    if (string.Equals(slot, baseSlot, StringComparison.Ordinal))
                        explicitSlots.Add(baseSlot);

                    if (valueNode is not YamlSequenceNode layers)
                        continue;

                    for (var i = 0; i < layers.Children.Count; i++)
                    {
                        if (layers.Children[i] is not YamlMappingNode layer)
                            continue;

                        var layerPath = GetScalar(layer, "sprite") ?? clothingBasePath;
                        var layerState = GetScalar(layer, "state") ?? ClothingStateMap.GetEquippedState(
                            baseSlot,
                            clothing.GetScalar("equippedPrefix"),
                            clothing.GetScalar("equippedState"));
                        Add(
                            "Clothing",
                            $"clothingVisuals.{slot}[{i}]",
                            layerPath,
                            layerState,
                            slot,
                            false,
                            null,
                            hasExplicitPath: GetScalar(layer, "sprite") != null);
                    }
                }
            }

            var prefix = clothing.GetScalar("equippedPrefix");
            var equippedState = clothing.GetScalar("equippedState");
            foreach (var slot in GetSlots(clothing))
            {
                if (explicitSlots.Contains(slot))
                    continue;

                var state = ClothingStateMap.GetEquippedState(slot, prefix, equippedState);
                Add("Clothing", "Clothing.slots", clothingBasePath, state, slot, true, "default equipped state");
            }
        }

        if (item != null)
        {
            var explicitHands = new HashSet<string>(StringComparer.Ordinal);
            if (item.Fields.TryGetValue("inhandVisuals", out var visualsNode) &&
                visualsNode is YamlMappingNode visuals)
            {
                foreach (var (keyNode, valueNode) in visuals.Children)
                {
                    if (keyNode is not YamlScalarNode key || string.IsNullOrWhiteSpace(key.Value))
                        continue;

                    var hand = key.Value;
                    explicitHands.Add(hand);
                    if (valueNode is not YamlSequenceNode layers)
                        continue;

                    for (var i = 0; i < layers.Children.Count; i++)
                    {
                        if (layers.Children[i] is not YamlMappingNode layer)
                            continue;

                        var layerPath = GetScalar(layer, "sprite") ?? itemBasePath;
                        var layerState = GetScalar(layer, "state") ?? $"inhand-{hand}";
                        Add(
                            "Item",
                            $"inhandVisuals.{hand}[{i}]",
                            layerPath,
                            layerState,
                            hand,
                            false,
                            null,
                            hasExplicitPath: GetScalar(layer, "sprite") != null);
                    }
                }
            }

            var heldPrefix = item.GetScalar("heldPrefix");
            foreach (var hand in new[] { "left", "right" })
            {
                if (explicitHands.Contains(hand))
                    continue;

                var state = string.IsNullOrWhiteSpace(heldPrefix)
                    ? $"inhand-{hand}"
                    : $"{heldPrefix}-inhand-{hand}";
                Add("Item", "Item.sprite", itemBasePath, state, hand, true, "default inhand state");
            }

            if (item.Fields.TryGetValue("storedSprite", out var storedNode) && storedNode is YamlMappingNode stored)
            {
                Add(
                    "Item",
                    "Item.storedSprite",
                    GetScalar(stored, "sprite") ?? itemBasePath,
                    GetScalar(stored, "state") ?? "icon",
                    null,
                    false,
                    "storage UI sprite",
                    hasExplicitPath: GetScalar(stored, "sprite") != null);
            }
        }

        return result;

        void Add(
            string componentType,
            string origin,
            string? rawPath,
            string? state,
            string? slot,
            bool derived,
            string? note,
            bool hasExplicitPath = false)
        {
            var normalized = SpritePath.NormalizeRsiPath(rawPath);
            if (normalized == null || string.IsNullOrWhiteSpace(state))
                return;

            var rsi = RsiReader.TryLoad(_workspace, normalized);
            var stateAsset = rsi?.FindState(state);
            result.Add(new SpriteReference
            {
                ComponentType = componentType,
                Origin = origin,
                RsiPath = normalized,
                State = state,
                Slot = slot,
                IsDerived = derived,
                Note = note,
                RsiDirectory = rsi?.DirectoryPath,
                PngPath = stateAsset?.PngPath,
                RsiExists = rsi != null,
                StateExists = stateAsset != null,
                PngExists = stateAsset?.PngExists == true,
                DimensionsValid = stateAsset?.HasValidDimensions == true,
                HasExplicitRsiPath = hasExplicitPath,
            });
        }
    }

    private static IEnumerable<string> GetSlots(EffectiveComponent clothing)
    {
        if (!clothing.Fields.TryGetValue("slots", out var node))
            yield break;

        if (node is YamlScalarNode scalar)
        {
            if (!string.IsNullOrWhiteSpace(scalar.Value))
                yield return ClothingStateMap.NormalizeSlot(scalar.Value);
            yield break;
        }

        if (node is not YamlSequenceNode sequence)
            yield break;

        foreach (var child in sequence.Children.OfType<YamlScalarNode>())
        {
            if (!string.IsNullOrWhiteSpace(child.Value))
                yield return ClothingStateMap.NormalizeSlot(child.Value!);
        }
    }

    private static string? GetScalar(YamlMappingNode mapping, string key)
    {
        foreach (var (keyNode, valueNode) in mapping.Children)
        {
            if (keyNode is YamlScalarNode scalar &&
                string.Equals(scalar.Value, key, StringComparison.Ordinal) &&
                valueNode is YamlScalarNode value)
            {
                return value.Value;
            }
        }

        return null;
    }
}
