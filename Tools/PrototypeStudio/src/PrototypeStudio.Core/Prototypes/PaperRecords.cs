using System.Diagnostics;
using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.Core.Prototypes;

public readonly record struct PaperMargin(double Left, double Top, double Right, double Bottom)
{
    public static readonly PaperMargin Zero = new(0, 0, 0, 0);
}

public sealed class PaperVisualRecord
{
    public string? BackgroundImagePath { get; init; }
    public RgbaColor BackgroundModulate { get; init; } = RgbaColor.White;
    public bool BackgroundImageTile { get; init; }
    public string? HeaderImagePath { get; init; }
    public RgbaColor HeaderImageModulate { get; init; } = RgbaColor.White;
    public PaperMargin HeaderMargin { get; init; } = PaperMargin.Zero;
    public string? FooterImagePath { get; init; }
    public RgbaColor FooterImageModulate { get; init; } = RgbaColor.White;
    public PaperMargin FooterMargin { get; init; } = PaperMargin.Zero;
    public string? ContentImagePath { get; init; }
    public RgbaColor ContentImageModulate { get; init; } = RgbaColor.White;
    public PaperMargin ContentMargin { get; init; } = PaperMargin.Zero;
    public int ContentImageNumLines { get; init; } = 1;
    public RgbaColor FontAccentColor { get; init; } = new(223, 223, 213);
}

public sealed class PaperRecord
{
    public required string Id { get; init; }
    public string? Name { get; init; }
    public string? Description { get; init; }
    public string? Suffix { get; init; }
    public bool Abstract { get; init; }
    public bool IsManaged { get; init; }
    public string? ManagedSource { get; init; }
    public required IReadOnlyList<string> Parents { get; init; }
    public required string Group { get; init; }
    public required string FilePath { get; init; }
    public required string RelativePath { get; init; }
    public int DocumentIndex { get; init; }
    public int EntityIndex { get; init; }
    public int Line { get; init; }
    public required string Content { get; set; }
    public bool ContentIsLocal { get; set; }
    public string? StampState { get; init; }
    public required PaperVisualRecord Visuals { get; init; }

    public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Id : Name;
    public bool HasContent => !string.IsNullOrWhiteSpace(Content);
    public string ManagedLabel => IsManaged
        ? string.IsNullOrWhiteSpace(ManagedSource)
            ? "Managed by Prototype Studio"
            : $"Managed by Prototype Studio · cloned from {ManagedSource}"
        : string.Empty;
    public string Details => $"{Content.Length:N0} chars · {Group}";
    public string ContentSourceLabel => ContentIsLocal ? "content defined here" : "content inherited from a parent";
    public override string ToString() => $"{DisplayName} ({Id})";
}

public sealed class PaperScanResult
{
    public required IReadOnlyList<PaperRecord> Papers { get; init; }
    public required IReadOnlyDictionary<string, PaperRecord> PapersById { get; init; }
    public required TimeSpan Elapsed { get; init; }
}

public static class PaperScanner
{
    public static PaperScanResult Scan(
        WorkspaceInfo workspace,
        PrototypeScanResult scan,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        _ = workspace;
        var stopwatch = Stopwatch.StartNew();
        var papers = new List<PaperRecord>();
        var resolver = new InheritanceResolver(scan);
        var index = 0;

        foreach (var record in scan.Records)
        {
            cancellationToken.ThrowIfCancellationRequested();
            index++;
            if (index % 2000 == 0)
                progress?.Report($"Scanning paperwork... {index:N0}/{scan.Records.Count:N0}");

            var components = resolver.ResolveComponents(record);
            if (!components.TryGetValue("Paper", out var paper))
                continue;

            var content = paper.GetScalar("content") ?? string.Empty;
            var visuals = components.TryGetValue("PaperVisuals", out var visualComponent)
                ? ParseVisuals(visualComponent)
                : new PaperVisualRecord();

            papers.Add(new PaperRecord
            {
                Id = record.Id,
                Name = record.Name,
                Description = record.Description,
                Suffix = record.Suffix,
                Abstract = record.Abstract,
                IsManaged = record.IsManaged,
                ManagedSource = record.ManagedSource,
                Parents = record.Parents,
                Group = GetGroup(record.RelativePath),
                FilePath = record.FilePath,
                RelativePath = record.RelativePath,
                DocumentIndex = record.DocumentIndex,
                EntityIndex = record.EntityIndex,
                Line = record.Line,
                Content = content,
                ContentIsLocal = HasLocalContent(record),
                StampState = paper.GetScalar("stampState"),
                Visuals = visuals,
            });
        }

        var byId = papers
            .GroupBy(paper => paper.Id, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.First(), StringComparer.Ordinal);

        return new PaperScanResult
        {
            Papers = papers
                .OrderBy(paper => paper.Group, StringComparer.OrdinalIgnoreCase)
                .ThenBy(paper => paper.DisplayName, StringComparer.OrdinalIgnoreCase)
                .ThenBy(paper => paper.Id, StringComparer.Ordinal)
                .ToList(),
            PapersById = byId,
            Elapsed = stopwatch.Elapsed,
        };
    }

    private static bool HasLocalContent(PrototypeRecord record)
    {
        if (!record.Components.TryGetValue("Paper", out var paper))
            return false;

        foreach (var (key, _) in paper.Children)
        {
            if (key is YamlDotNet.RepresentationModel.YamlScalarNode scalar &&
                string.Equals(scalar.Value, "content", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static PaperVisualRecord ParseVisuals(EffectiveComponent component)
    {
        return new PaperVisualRecord
        {
            BackgroundImagePath = component.GetScalar("backgroundImagePath"),
            BackgroundModulate = RgbaColor.Parse(component.GetScalar("backgroundModulate"), RgbaColor.White),
            BackgroundImageTile = ParseBool(component.GetScalar("backgroundImageTile")),
            HeaderImagePath = component.GetScalar("headerImagePath"),
            HeaderImageModulate = RgbaColor.Parse(component.GetScalar("headerImageModulate"), RgbaColor.White),
            HeaderMargin = ParseMargin(component.GetScalar("headerMargin")),
            FooterImagePath = component.GetScalar("footerImagePath"),
            FooterImageModulate = RgbaColor.Parse(component.GetScalar("footerImageModulate"), RgbaColor.White),
            FooterMargin = ParseMargin(component.GetScalar("footerMargin")),
            ContentImagePath = component.GetScalar("contentImagePath"),
            ContentImageModulate = RgbaColor.Parse(component.GetScalar("contentImageModulate"), RgbaColor.White),
            ContentMargin = ParseMargin(component.GetScalar("contentMargin")),
            ContentImageNumLines = ParseInt(component.GetScalar("contentImageNumLines"), 1),
            FontAccentColor = RgbaColor.Parse(component.GetScalar("fontAccentColor"), new RgbaColor(223, 223, 213)),
        };
    }

    private static bool ParseBool(string? value)
    {
        return bool.TryParse(value, out var result) && result;
    }

    private static int ParseInt(string? value, int fallback)
    {
        return int.TryParse(value, System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture, out var result)
            ? result
            : fallback;
    }

    private static PaperMargin ParseMargin(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return PaperMargin.Zero;

        var parts = value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 4)
            return PaperMargin.Zero;

        double Parse(int index) =>
            double.TryParse(parts[index], System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var number)
                ? number
                : 0;

        return new PaperMargin(Parse(0), Parse(1), Parse(2), Parse(3));
    }

    private static string GetGroup(string relativePath)
    {
        var normalized = relativePath.Replace('\\', '/');
        var fileName = Path.GetFileNameWithoutExtension(normalized);

        return fileName.ToLowerInvariant() switch
        {
            "forms_nfsd" => "NFSD forms",
            "forms_sr" => "Station Representative forms",
            "forms_stc" => "STC forms",
            "forms_doc" => "DoC forms",
            "forms_medical" => "Medical forms",
            "misc" => "Misc paperwork",
            _ when normalized.Contains("/Shipyard/", StringComparison.OrdinalIgnoreCase) => "Shipyard manuals",
            _ when normalized.Contains("/Mail/", StringComparison.OrdinalIgnoreCase) => "Mail",
            _ when normalized.Contains("/Catalog/Fills/Paper/", StringComparison.OrdinalIgnoreCase) => "Paper forms",
            _ when normalized.Contains("Entities/Objects/Misc/paper.yml", StringComparison.OrdinalIgnoreCase) => "Paper items",
            _ => "Other paperwork",
        };
    }
}
