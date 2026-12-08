using System.Buffers.Binary;
using System.Text.Json;
using System.Text.Json.Serialization;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.Core.Assets;

public sealed class RsiSize
{
    [JsonPropertyName("x")]
    public int X { get; set; } = 32;

    [JsonPropertyName("y")]
    public int Y { get; set; } = 32;
}

public sealed class RsiStateMetadata
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("directions")]
    public int? Directions { get; set; }

    [JsonPropertyName("delays")]
    public float[][]? Delays { get; set; }
}

public sealed class RsiMetadata
{
    [JsonPropertyName("version")]
    public int Version { get; set; }

    [JsonPropertyName("license")]
    public string? License { get; set; }

    [JsonPropertyName("copyright")]
    public string? Copyright { get; set; }

    [JsonPropertyName("size")]
    public RsiSize Size { get; set; } = new();

    [JsonPropertyName("states")]
    public List<RsiStateMetadata> States { get; set; } = new();
}

public sealed class RsiFrame
{
    public required int Direction { get; init; }
    public required int Frame { get; init; }
    public required int Index { get; init; }
    public required int Row { get; init; }
    public required int Column { get; init; }
    public required int X { get; init; }
    public required int Y { get; init; }
}

public sealed class RsiStateAsset
{
    public required RsiStateMetadata Metadata { get; init; }
    public required string PngPath { get; init; }
    public int Directions { get; init; }
    public int FrameCount { get; init; }
    public int? ImageWidth { get; init; }
    public int? ImageHeight { get; init; }
    public int? Columns { get; init; }
    public int? Rows { get; init; }
    public List<RsiFrame> Frames { get; init; } = new();

    public bool PngExists => File.Exists(PngPath);
    public bool HasValidDimensions =>
        ImageWidth is { } width &&
        ImageHeight is { } height &&
        Columns is > 0 &&
        Rows is > 0 &&
        width % MetadataSizeX == 0 &&
        height % MetadataSizeY == 0 &&
        Frames.Count <= Columns.Value * Rows.Value;

    public int MetadataSizeX { get; init; } = 32;
    public int MetadataSizeY { get; init; } = 32;

    public string DimensionsLabel => ImageWidth is { } width && ImageHeight is { } height
        ? $"{width}x{height}"
        : "missing PNG";

    public string FrameLabel => $"{Directions} dir, {FrameCount} frame(s)";
}

public sealed class RsiAsset
{
    public required string DirectoryPath { get; init; }
    public required string MetaPath { get; init; }
    public required RsiMetadata Metadata { get; init; }
    public required List<RsiStateAsset> States { get; init; }
    public required List<string> Issues { get; init; }

    public RsiStateAsset? FindState(string state)
    {
        return States.FirstOrDefault(candidate =>
            string.Equals(candidate.Metadata.Name, state, StringComparison.Ordinal));
    }
}

public static class RsiReader
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
    };

    public static RsiAsset? TryLoad(WorkspaceInfo workspace, string? rsiPath)
    {
        var directory = SpritePath.ResolveRsiDirectory(workspace, rsiPath);
        if (directory == null)
            return null;

        var metaPath = Path.Combine(directory, "meta.json");
        if (!File.Exists(metaPath))
            return null;

        try
        {
            var metadata = JsonSerializer.Deserialize<RsiMetadata>(File.ReadAllText(metaPath), JsonOptions);
            if (metadata == null)
                return null;

            var issues = new List<string>();
            var states = new List<RsiStateAsset>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            foreach (var state in metadata.States)
            {
                if (string.IsNullOrWhiteSpace(state.Name))
                {
                    issues.Add("RSI contains a state with no name.");
                    continue;
                }

                if (!seen.Add(state.Name))
                {
                    issues.Add($"Duplicate RSI state '{state.Name}'.");
                    continue;
                }

                var pngPath = Path.Combine(directory, state.Name + ".png");
                var dimensions = File.Exists(pngPath) ? PngHeader.Read(pngPath) : null;
                var directions = state.Directions is 1 or 4 or 8 ? state.Directions.Value : 1;
                var delays = NormalizeDelays(state.Delays, directions);
                var frameCount = delays.Sum(list => list.Length);

                int? columns = null;
                int? rows = null;
                var frames = new List<RsiFrame>();
                if (dimensions is { } size)
                {
                    if (size.Width % metadata.Size.X == 0 && size.Height % metadata.Size.Y == 0)
                    {
                        columns = size.Width / Math.Max(1, metadata.Size.X);
                        rows = size.Height / Math.Max(1, metadata.Size.Y);
                    }
                    else
                    {
                        issues.Add($"'{state.Name}' image size {size.Width}x{size.Height} is not a multiple of {metadata.Size.X}x{metadata.Size.Y}.");
                    }
                }
                else
                {
                    issues.Add($"Missing image for state '{state.Name}'.");
                }

                if (columns is > 0)
                {
                    var offset = 0;
                    for (var direction = 0; direction < delays.Length; direction++)
                    {
                        for (var frame = 0; frame < delays[direction].Length; frame++)
                        {
                            var index = offset + frame;
                            var column = index % columns.Value;
                            var row = index / columns.Value;
                            frames.Add(new RsiFrame
                            {
                                Direction = direction,
                                Frame = frame,
                                Index = index,
                                Row = row,
                                Column = column,
                                X = column * metadata.Size.X,
                                Y = row * metadata.Size.Y,
                            });
                        }

                        offset += delays[direction].Length;
                    }

                    if (frames.Count > columns.Value * (rows ?? 0))
                        issues.Add($"'{state.Name}' needs {frames.Count} frames but the image only has {columns.Value * (rows ?? 0)} slots.");
                }

                states.Add(new RsiStateAsset
                {
                    Metadata = state,
                    PngPath = pngPath,
                    Directions = directions,
                    FrameCount = frameCount,
                    ImageWidth = dimensions?.Width,
                    ImageHeight = dimensions?.Height,
                    Columns = columns,
                    Rows = rows,
                    Frames = frames,
                    MetadataSizeX = metadata.Size.X,
                    MetadataSizeY = metadata.Size.Y,
                });
            }

            return new RsiAsset
            {
                DirectoryPath = directory,
                MetaPath = metaPath,
                Metadata = metadata,
                States = states,
                Issues = issues,
            };
        }
        catch (Exception ex)
        {
            return new RsiAsset
            {
                DirectoryPath = directory,
                MetaPath = metaPath,
                Metadata = new RsiMetadata(),
                States = new List<RsiStateAsset>(),
                Issues = new List<string> { "Could not read RSI metadata: " + ex.Message },
            };
        }
    }

    private static float[][] NormalizeDelays(float[][]? delays, int directions)
    {
        if (delays == null || delays.Length == 0)
        {
            return Enumerable.Range(0, directions)
                .Select(_ => new[] { 1f })
                .ToArray();
        }

        if (delays.Length != directions)
        {
            // Be permissive while inspecting: use the provided directions, padding or trimming.
            var result = new float[directions][];
            for (var i = 0; i < directions; i++)
                result[i] = i < delays.Length && delays[i].Length > 0 ? delays[i] : new[] { 1f };
            return result;
        }

        return delays.Select(list => list.Length == 0 ? new[] { 1f } : list).ToArray();
    }
}

public static class SpritePath
{
    public static string? NormalizeRsiPath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var path = raw.Trim().Trim('"', '\'').Replace('\\', '/');
        if (path.StartsWith("/Textures/", StringComparison.OrdinalIgnoreCase))
            path = path["/Textures/".Length..];
        else if (path.StartsWith("Textures/", StringComparison.OrdinalIgnoreCase))
            path = path["Textures/".Length..];
        else if (path.StartsWith('/'))
            path = path[1..];
        else if (path.StartsWith("./", StringComparison.Ordinal))
            path = path[2..];

        return string.IsNullOrWhiteSpace(path) ? null : path;
    }

    public static string? ResolveRsiDirectory(WorkspaceInfo workspace, string? raw)
    {
        var normalized = NormalizeRsiPath(raw);
        if (normalized == null)
            return null;

        var candidate = Path.Combine(workspace.TexturesPath, normalized.Replace('/', Path.DirectorySeparatorChar));
        if (Directory.Exists(candidate))
            return candidate;

        if (!candidate.EndsWith(".rsi", StringComparison.OrdinalIgnoreCase))
        {
            var withSuffix = candidate + ".rsi";
            if (Directory.Exists(withSuffix))
                return withSuffix;
        }

        return ResolveCaseInsensitive(workspace.TexturesPath, normalized);
    }

    private static string? ResolveCaseInsensitive(string root, string relative)
    {
        var segments = relative.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var current = root;
        foreach (var segment in segments)
        {
            if (!Directory.Exists(current))
                return null;

            var exact = Path.Combine(current, segment);
            if (Directory.Exists(exact) || File.Exists(exact))
            {
                current = exact;
                continue;
            }

            var match = Directory.EnumerateFileSystemEntries(current)
                .FirstOrDefault(path => string.Equals(Path.GetFileName(path), segment, StringComparison.OrdinalIgnoreCase));

            if (match == null)
                return null;

            current = match;
        }

        return Directory.Exists(current) ? current : null;
    }
}

public static class PngHeader
{
    private static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };

    public static (int Width, int Height)? Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            Span<byte> header = stackalloc byte[24];
            stream.ReadExactly(header);

            if (!header[..8].SequenceEqual(Signature))
                return null;

            var width = BinaryPrimitives.ReadInt32BigEndian(header.Slice(16, 4));
            var height = BinaryPrimitives.ReadInt32BigEndian(header.Slice(20, 4));
            return width > 0 && height > 0 ? (width, height) : null;
        }
        catch
        {
            return null;
        }
    }
}
