using PrototypeStudio.Core.Assets;
using YamlDotNet.RepresentationModel;

namespace PrototypeStudio.Core.Prototypes;

public static class CharacterProfileImporter
{
    public static CharacterReference Import(string text, PrototypeScanResult scan)
    {
        var warnings = new List<string>();
        var stream = new YamlStream();
        stream.Load(new StringReader(text));

        if (stream.Documents.Count == 0 || stream.Documents[0].RootNode is not YamlMappingNode root)
        {
            return new CharacterReference
            {
                Warnings = new[] { "The YAML file does not contain a character profile mapping." },
            };
        }

        var profile = root;
        if (TryGetChild(root, "profile", out var profileNode) && profileNode is YamlMappingNode profileMapping)
            profile = profileMapping;

        var name = GetScalar(profile, "name");
        var species = GetScalar(profile, "species");
        var appearance = TryGetChild(profile, "appearance", out var appearanceNode) &&
                         appearanceNode is YamlMappingNode appearanceMapping
            ? appearanceMapping
            : null;

        RgbaColor? skinColor = null;
        var skinText = appearance == null ? null : GetScalar(appearance, "skinColor");
        if (RgbaColor.TryParse(skinText, out var parsedSkin))
            skinColor = parsedSkin;

        var legStyle = appearance == null ? null : GetScalar(appearance, "legStyle");
        var selections = new List<MarkingSelection>();
        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (appearance != null &&
            TryGetChild(appearance, "markings", out var markingsNode) &&
            markingsNode is YamlSequenceNode markings)
        {
            foreach (var child in markings.Children.OfType<YamlMappingNode>())
            {
                var markingId = GetScalar(child, "markingId");
                if (string.IsNullOrWhiteSpace(markingId))
                    continue;

                if (!scan.MarkingsById.TryGetValue(markingId, out var marking))
                {
                    warnings.Add($"Marking '{markingId}' is not defined in this workspace.");
                    continue;
                }

                if (marking.IsGenital || marking.IsUndergarment)
                    continue;

                var colors = GetColorList(child, "markingColor");
                selections.Add(new MarkingSelection
                {
                    MarkingId = markingId,
                    Colors = colors.Count == 0 ? new[] { RgbaColor.White } : colors,
                });
                seen.Add(markingId);
            }
        }

        // Hair and facial hair are markings in SS14. They are not clothes, so keep them
        // when the profile exposes them outside the markings list.
        AddStandaloneMarking("hair", "hairColor");
        AddStandaloneMarking("facialHair", "facialHairColor");

        return new CharacterReference
        {
            Name = name,
            SpeciesId = species,
            SkinColor = skinColor,
            LegStyle = legStyle,
            Markings = selections,
            Warnings = warnings,
        };

        void AddStandaloneMarking(string idField, string colorField)
        {
            if (appearance == null)
                return;

            var markingId = GetScalar(appearance, idField);
            if (string.IsNullOrWhiteSpace(markingId) || !seen.Add(markingId))
                return;

            if (!scan.MarkingsById.TryGetValue(markingId, out var marking))
                return;

            if (marking.IsGenital || marking.IsUndergarment)
                return;

            var colors = new List<RgbaColor>();
            if (RgbaColor.TryParse(GetScalar(appearance, colorField), out var color))
                colors.Add(color);

            selections.Add(new MarkingSelection
            {
                MarkingId = markingId,
                Colors = colors.Count == 0 ? new[] { RgbaColor.White } : colors,
            });
        }
    }

    private static List<RgbaColor> GetColorList(YamlMappingNode mapping, string key)
    {
        var result = new List<RgbaColor>();
        if (!TryGetChild(mapping, key, out var node) || node is not YamlSequenceNode sequence)
            return result;

        foreach (var child in sequence.Children.OfType<YamlScalarNode>())
        {
            if (RgbaColor.TryParse(child.Value, out var color))
                result.Add(color);
        }

        return result;
    }

    private static string? GetScalar(YamlMappingNode mapping, string key)
    {
        return TryGetChild(mapping, key, out var node) && node is YamlScalarNode scalar
            ? scalar.Value
            : null;
    }

    private static bool TryGetChild(YamlMappingNode mapping, string key, out YamlNode node)
    {
        foreach (var (keyNode, valueNode) in mapping.Children)
        {
            if (keyNode is YamlScalarNode scalar &&
                string.Equals(scalar.Value, key, StringComparison.Ordinal))
            {
                node = valueNode;
                return true;
            }
        }

        node = null!;
        return false;
    }
}
