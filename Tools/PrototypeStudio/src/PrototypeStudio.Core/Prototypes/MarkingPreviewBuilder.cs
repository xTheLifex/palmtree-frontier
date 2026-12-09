using PrototypeStudio.Core.Assets;
using YamlDotNet.RepresentationModel;

namespace PrototypeStudio.Core.Prototypes;

public sealed class MarkingPreviewLayer
{
    public required string RsiPath { get; init; }
    public required string State { get; init; }
    public required string Layer { get; init; }
    public RgbaColor? Tint { get; init; }
    public float Alpha { get; init; } = 1f;
    public bool IsBase { get; init; }
    public required string Source { get; init; }
}

public sealed class MarkingPreviewPlan
{
    public required IReadOnlyList<MarkingPreviewLayer> Layers { get; init; }
    public required IReadOnlyList<string> Warnings { get; init; }
    public int Width { get; init; } = 32;
    public int Height { get; init; } = 32;
}

public sealed class MarkingPreviewBuilder
{
    private static readonly string[] FallbackLayerOrder =
    {
        "TailBehind",
        "Chest",
        "Head",
        "Snout",
        "Eyes",
        "RArm",
        "LArm",
        "RLegBehind",
        "LLegBehind",
        "RLeg",
        "LLeg",
        "GenitalLow",
        "UndergarmentBottom",
        "UndergarmentTop",
        "UndershirtUnderclothes",
        "LFootBehind",
        "RFootBehind",
        "LFoot",
        "RFoot",
        "LHand",
        "RHand",
        "TailOversuit",
        "GenitalUnder",
        "UndershirtOverclothes",
        "SnoutCover",
        "FacialHair",
        "Hair",
        "HeadSide",
        "NeckFluff",
        "HeadTop",
        "Tail",
        "Genital",
        "Special",
        "Overlay",
    };

    public MarkingPreviewPlan Build(
        PrototypeScanResult scan,
        SpeciesRecord species,
        MarkingRecord? selectedMarking,
        IReadOnlyList<MarkingSelection> referenceMarkings,
        RgbaColor skinColor,
        RgbaColor markingColor,
        PrototypeRecord? equipment = null,
        bool includeInhand = true)
    {
        var warnings = new List<string>();
        var layers = GetLayerOrder(scan, species, warnings);
        var speciesSprites = species.SpriteSet != null &&
                             scan.SpeciesBaseSprites.TryGetValue(species.SpriteSet, out var set)
            ? set
            : null;

        if (speciesSprites == null)
            warnings.Add($"No speciesBaseSprites entry found for {species.Id}.");

        var byLayer = new Dictionary<string, List<MarkingPreviewLayer>>(StringComparer.Ordinal);
        var hiddenBaseLayers = new HashSet<string>(StringComparer.Ordinal);

        if (speciesSprites != null)
        {
            foreach (var (layer, baseSpriteId) in speciesSprites.Sprites)
            {
                if (!scan.HumanoidBaseSprites.TryGetValue(baseSpriteId, out var baseSprite) ||
                    baseSprite.BaseSprite == null)
                {
                    continue;
                }

                Add(layer, new MarkingPreviewLayer
                {
                    RsiPath = SpritePath.NormalizeRsiPath(baseSprite.BaseSprite.RsiPath) ?? baseSprite.BaseSprite.RsiPath,
                    State = baseSprite.BaseSprite.State,
                    Layer = layer,
                    Tint = layer.Equals("Eyes", StringComparison.OrdinalIgnoreCase)
                        ? RgbaColor.Parse("#202020", RgbaColor.White)
                        : baseSprite.MatchSkin ? skinColor : null,
                    Alpha = Math.Clamp(baseSprite.LayerAlpha, 0f, 1f),
                    IsBase = true,
                    Source = baseSpriteId,
                });
            }
        }

        var selections = new List<MarkingSelection>();
        selections.AddRange(referenceMarkings);
        if (selectedMarking != null)
        {
            selections.Add(new MarkingSelection
            {
                MarkingId = selectedMarking.Id,
                Colors = new[] { markingColor },
            });
        }

        foreach (var selection in selections)
        {
            if (!scan.MarkingsById.TryGetValue(selection.MarkingId, out var marking))
            {
                warnings.Add($"Marking prototype '{selection.MarkingId}' was not found.");
                continue;
            }

            if (marking.Category.StartsWith("Base", StringComparison.OrdinalIgnoreCase))
            {
                var hidden = BaseCategoryToLayer(marking.Category, marking.BodyPart);
                if (hidden != null)
                    hiddenBaseLayers.Add(hidden);
            }

            for (var i = 0; i < marking.Sprites.Count; i++)
            {
                var sprite = marking.Sprites[i];
                var layer = marking.Layering.TryGetValue(sprite.State, out var overrideLayer)
                    ? overrideLayer
                    : marking.BodyPart;

                if (string.IsNullOrWhiteSpace(layer))
                    layer = "Overlay";

                var color = i < selection.Colors.Count
                    ? selection.Colors[i]
                    : selection.Colors.Count > 0
                        ? selection.Colors[0]
                        : markingColor;

                Add(layer, new MarkingPreviewLayer
                {
                    RsiPath = SpritePath.NormalizeRsiPath(sprite.RsiPath) ?? sprite.RsiPath,
                    State = sprite.State,
                    Layer = layer,
                    Tint = color,
                    IsBase = false,
                    Source = marking.Id,
                });
            }
        }

        if (equipment != null)
            AddEquipment(equipment);

        var result = new List<MarkingPreviewLayer>();
        foreach (var layer in layers)
        {
            if (!byLayer.TryGetValue(layer, out var layerItems))
                continue;

            foreach (var item in layerItems)
            {
                if (item.IsBase && hiddenBaseLayers.Contains(layer))
                    continue;
                result.Add(item);
            }
        }

        // Markings whose layer was not present in the mob's Sprite map still need to render.
        foreach (var (layer, layerItems) in byLayer)
        {
            if (layers.Contains(layer, StringComparer.Ordinal))
                continue;

            result.AddRange(layerItems);
        }

        return new MarkingPreviewPlan
        {
            Layers = result,
            Warnings = warnings,
        };

        void Add(string layer, MarkingPreviewLayer previewLayer)
        {
            if (!byLayer.TryGetValue(layer, out var list))
            {
                list = new List<MarkingPreviewLayer>();
                byLayer[layer] = list;
            }

            list.Add(previewLayer);
        }

        void AddEquipment(PrototypeRecord equipmentRecord)
        {
            var inheritance = new InheritanceResolver(scan);
            var components = inheritance.ResolveComponents(equipmentRecord);
            components.TryGetValue("Sprite", out var sprite);
            components.TryGetValue("Clothing", out var clothing);
            components.TryGetValue("Item", out var item);

            var spriteBasePath = sprite?.GetScalar("sprite");
            var clothingBasePath = clothing?.GetScalar("sprite") ?? spriteBasePath;
            var itemBasePath = item?.GetScalar("sprite") ?? spriteBasePath;

            if (clothing != null)
            {
                var visuals = clothing.GetMapping("clothingVisuals");
                var explicitSlots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (visuals != null)
                {
                    foreach (var (keyNode, valueNode) in visuals.Children)
                    {
                        if (keyNode is not YamlScalarNode key || string.IsNullOrWhiteSpace(key.Value))
                            continue;

                        var slot = key.Value;
                        var baseSlot = slot.Contains('-') ? slot[..slot.IndexOf('-')] : slot;
                        explicitSlots.Add(baseSlot);

                        if (valueNode is not YamlSequenceNode layerSequence)
                            continue;

                        foreach (var layerNode in layerSequence.Children.OfType<YamlMappingNode>())
                        {
                            AddEquipmentLayer(
                                ClothingSlotToLayer(baseSlot),
                                GetScalar(layerNode, "sprite") ?? clothingBasePath,
                                GetScalar(layerNode, "state"),
                                GetScalar(layerNode, "color"),
                                GetBool(layerNode, "visible", true),
                                equipmentRecord.Id);
                        }
                    }
                }

                var prefix = clothing.GetScalar("equippedPrefix");
                var equippedState = clothing.GetScalar("equippedState");
                foreach (var slotFlag in GetSlots(clothing))
                {
                    var slot = ClothingStateMap.NormalizeSlot(slotFlag);
                    if (explicitSlots.Contains(slot))
                        continue;

                    var state = ClothingStateMap.GetEquippedState(slot, prefix, equippedState);
                    AddEquipmentLayer(
                        ClothingSlotToLayer(slot),
                        clothingBasePath,
                        state,
                        null,
                        true,
                        equipmentRecord.Id);
                }
            }

            if (item != null && includeInhand)
            {
                var visuals = item.GetMapping("inhandVisuals");
                var explicitHands = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (visuals != null)
                {
                    foreach (var (keyNode, valueNode) in visuals.Children)
                    {
                        if (keyNode is not YamlScalarNode key || string.IsNullOrWhiteSpace(key.Value))
                            continue;

                        var hand = key.Value;
                        explicitHands.Add(hand);
                        if (valueNode is not YamlSequenceNode layerSequence)
                            continue;

                        foreach (var layerNode in layerSequence.Children.OfType<YamlMappingNode>())
                        {
                            AddEquipmentLayer(
                                hand.Equals("left", StringComparison.OrdinalIgnoreCase) ? "LHand" : "RHand",
                                GetScalar(layerNode, "sprite") ?? itemBasePath,
                                GetScalar(layerNode, "state"),
                                GetScalar(layerNode, "color"),
                                GetBool(layerNode, "visible", true),
                                equipmentRecord.Id);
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
                    AddEquipmentLayer(
                        hand.Equals("left", StringComparison.OrdinalIgnoreCase) ? "LHand" : "RHand",
                        itemBasePath,
                        state,
                        null,
                        true,
                        equipmentRecord.Id);
                }
            }

            void AddEquipmentLayer(
                string layer,
                string? rsiPath,
                string? state,
                string? colorText,
                bool visible,
                string source)
            {
                if (!visible || string.IsNullOrWhiteSpace(rsiPath) || string.IsNullOrWhiteSpace(state))
                    return;

                RgbaColor? tint = RgbaColor.TryParse(colorText, out var color) ? color : null;
                Add(layer, new MarkingPreviewLayer
                {
                    RsiPath = SpritePath.NormalizeRsiPath(rsiPath) ?? rsiPath,
                    State = state,
                    Layer = layer,
                    Tint = tint,
                    IsBase = false,
                    Source = source,
                });
            }
        }
    }

    private static IEnumerable<string> GetSlots(EffectiveComponent clothing)
    {
        if (!clothing.Fields.TryGetValue("slots", out var node))
            yield break;

        if (node is YamlScalarNode scalar)
        {
            if (!string.IsNullOrWhiteSpace(scalar.Value))
                yield return scalar.Value;
            yield break;
        }

        if (node is not YamlSequenceNode sequence)
            yield break;

        foreach (var child in sequence.Children.OfType<YamlScalarNode>())
        {
            if (!string.IsNullOrWhiteSpace(child.Value))
                yield return child.Value!;
        }
    }

    private static string ClothingSlotToLayer(string slot)
    {
        return slot switch
        {
            "head" => "head",
            "eyes" => "eyes",
            "ears" => "ears",
            "mask" => "mask",
            "outerClothing" => "outerClothing",
            "jumpsuit" => "jumpsuit",
            "neck" => "neck",
            "back" => "back",
            "belt" => "belt",
            "gloves" => "gloves",
            "shoes" => "shoes",
            "id" => "id",
            "suitstorage" => "suitstorage",
            "pocket1" => "pocket1",
            "pocket2" => "pocket2",
            _ => slot,
        };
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

    private static bool GetBool(YamlMappingNode mapping, string key, bool defaultValue)
    {
        var value = GetScalar(mapping, key);
        return string.IsNullOrWhiteSpace(value)
            ? defaultValue
            : string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    private static List<string> GetLayerOrder(
        PrototypeScanResult scan,
        SpeciesRecord species,
        List<string> warnings)
    {
        var order = new List<string>();
        if (species.Prototype != null &&
            scan.ById.TryGetValue(species.Prototype, out var mob))
        {
            var inheritance = new InheritanceResolver(scan);
            var components = inheritance.ResolveComponents(mob);
            if (components.TryGetValue("Sprite", out var sprite) &&
                sprite.Fields.TryGetValue("layers", out var layersNode) &&
                layersNode is YamlSequenceNode sequence)
            {
                foreach (var child in sequence.Children.OfType<YamlMappingNode>())
                {
                    if (!PrototypeScanner.TryGetChild(child, "map", out var mapNode))
                        continue;

                    var map = mapNode switch
                    {
                        YamlScalarNode scalar => scalar.Value,
                        YamlSequenceNode mapSequence => mapSequence.Children.OfType<YamlScalarNode>().FirstOrDefault()?.Value,
                        _ => null,
                    };

                    if (string.IsNullOrWhiteSpace(map))
                        continue;

                    var layer = map.Trim();
                    var dot = layer.LastIndexOf('.');
                    if (dot >= 0)
                        layer = layer[(dot + 1)..];

                    if (!order.Contains(layer, StringComparer.Ordinal))
                        order.Add(layer);
                }
            }
        }

        if (order.Count == 0)
        {
            warnings.Add($"Could not read Sprite layer order for {species.Id}; using the fallback order.");
            order.AddRange(FallbackLayerOrder);
        }

        return order;
    }

    private static string? BaseCategoryToLayer(string category, string bodyPart)
    {
        return category.ToLowerInvariant() switch
        {
            "basechest" => "Chest",
            "basehead" => "Head",
            "basearms" => bodyPart is "LArm" or "RArm" or "LHand" or "RHand" ? bodyPart : null,
            "baselegs" => bodyPart is "LLeg" or "RLeg" or "LFoot" or "RFoot" ? bodyPart : null,
            "baselarm" => "LArm",
            "baserarm" => "RArm",
            "baselhand" => "LHand",
            "baserhand" => "RHand",
            "baselleg" => "LLeg",
            "baserleg" => "RLeg",
            "baselfoot" => "LFoot",
            "baserfoot" => "RFoot",
            _ => null,
        };
    }
}
