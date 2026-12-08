using PrototypeStudio.Core.Assets;
using PrototypeStudio.Core.IO;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.Core.Prototypes;

public sealed class VariantRequest
{
    public required PrototypeRecord Source { get; init; }
    public required string NewId { get; init; }
    public required string Name { get; init; }
    public string? Description { get; init; }
    public string? Suffix { get; init; }
    public required string DestinationFile { get; init; }
    public bool CopyTextures { get; init; }
    public string? NewRsiPath { get; init; }
}

public sealed class VariantResult
{
    public bool Ok { get; init; }
    public string? Error { get; init; }
    public string? FilePath { get; init; }
    public string? BackupPath { get; init; }
    public string? NewRsiPath { get; init; }
    public string? Block { get; init; }
}

public sealed class PrototypeVariantService
{
    private readonly WorkspaceInfo _workspace;
    private readonly PrototypeScanResult _scan;
    private readonly InheritanceResolver _inheritance;
    private readonly PrototypeFileService _files = new();

    public PrototypeVariantService(WorkspaceInfo workspace, PrototypeScanResult scan)
    {
        _workspace = workspace;
        _scan = scan;
        _inheritance = new InheritanceResolver(scan);
    }

    public VariantResult Create(VariantRequest request, string? backupDirectory)
    {
        var newId = request.NewId.Trim();
        if (string.IsNullOrWhiteSpace(newId))
            return Fail("The new prototype ID cannot be empty.");

        if (_scan.ById.ContainsKey(newId))
            return Fail($"A prototype with id '{newId}' already exists.");

        if (!IsValidId(newId))
            return Fail("Prototype IDs may contain only letters, digits, underscores and hyphens.");

        var destination = Path.IsPathRooted(request.DestinationFile)
            ? Path.GetFullPath(request.DestinationFile)
            : Path.GetFullPath(Path.Combine(_workspace.RootPath, request.DestinationFile));

        if (!_workspace.IsInsidePrototypes(destination))
            return Fail("The destination must be inside Resources/Prototypes.");

        if (!IsUnderPalmtreeRoot(destination, _workspace.PrototypesPath))
        {
            return Fail(
                "Prototype Studio only creates prototypes under Resources/Prototypes/_PS so upstream folders stay clean. " +
                "Choose a path under _PS.");
        }

        string? createdRsiDirectory = null;
        var newRsiPath = SpritePath.NormalizeRsiPath(request.NewRsiPath);
        if (request.CopyTextures && string.IsNullOrWhiteSpace(newRsiPath))
            return Fail("Choose a destination RSI path when copying textures.");

        if (request.CopyTextures)
        {
            if (!newRsiPath!.EndsWith(".rsi", StringComparison.OrdinalIgnoreCase))
                newRsiPath += ".rsi";

            var references = new SpriteResolver(_workspace, _inheritance).Resolve(request.Source);
            var explicitLayers = references
                .Where(reference => reference.HasExplicitRsiPath)
                .Select(reference => reference.Origin)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (explicitLayers.Count > 0)
            {
                return Fail(
                    "This prototype uses explicit per-layer RSI paths (" + string.Join(", ", explicitLayers) +
                    "). Copy the textures manually so every layer keeps a valid path.");
            }

            var sourceRsis = references
                .Select(reference => reference.RsiPath)
                .Where(path => path != null)
                .Select(path => path!)
                .Distinct(StringComparer.Ordinal)
                .ToList();
            if (sourceRsis.Count == 0)
                return Fail("The selected prototype has no RSI sprite to copy.");

            if (sourceRsis.Count > 1)
            {
                return Fail(
                    "This prototype uses more than one RSI (" + string.Join(", ", sourceRsis) +
                    "). Copy the textures manually, then point the component sprites at the copy.");
            }

            var sourceRsi = sourceRsis[0];
            var sourceDirectory = SpritePath.ResolveRsiDirectory(_workspace, sourceRsi);
            if (sourceDirectory == null)
                return Fail($"The source RSI was not found: {sourceRsi}");

            var destinationDirectory = Path.Combine(
                _workspace.TexturesPath,
                newRsiPath.Replace('/', Path.DirectorySeparatorChar));

            if (Directory.Exists(destinationDirectory))
                return Fail($"The destination RSI already exists: {newRsiPath}");

            if (!_workspace.IsInsideTextures(destinationDirectory))
                return Fail("The destination RSI must be inside Resources/Textures.");

            if (!IsUnderPalmtreeRoot(destinationDirectory, _workspace.TexturesPath))
            {
                return Fail(
                    "Prototype Studio copies new RSI assets under Resources/Textures/_PS so upstream folders stay clean. " +
                    "Choose a path under _PS.");
            }

            CopyDirectory(sourceDirectory, destinationDirectory);
            createdRsiDirectory = destinationDirectory;
        }

        var block = BuildBlock(request, newRsiPath, request.CopyTextures);
        var existing = File.Exists(destination) ? _files.Read(destination) : null;
        var newText = existing == null
            ? block + "\n"
            : EnsureTrailingNewline(existing.Text) + "\n" + block + "\n";

        var save = _files.Save(
            _workspace,
            destination,
            newText,
            existing?.HasBom ?? false,
            existing?.Hash,
            backupDirectory);

        if (!save.Ok)
        {
            if (createdRsiDirectory != null)
            {
                try
                {
                    Directory.Delete(createdRsiDirectory, recursive: true);
                }
                catch
                {
                    // Leave the orphaned copy for the user to inspect.
                }
            }

            return Fail(save.Error ?? "Could not write the new prototype.");
        }

        return new VariantResult
        {
            Ok = true,
            FilePath = destination,
            BackupPath = save.BackupPath,
            NewRsiPath = request.CopyTextures ? newRsiPath : null,
            Block = block,
        };
    }

    private string BuildBlock(VariantRequest request, string? newRsiPath, bool copyTextures)
    {
        var lines = new List<string>
        {
            "# prototype-studio: managed",
            $"# prototype-studio-source: {request.Source.Id}",
            "# Generated by Prototype Studio. Keep these markers so the tool can recognize this prototype.",
            "- type: entity",
            $"  parent: {YamlPatcher.FormatScalar(request.Source.Id, null)}",
            $"  id: {YamlPatcher.FormatScalar(request.NewId.Trim(), null)}",
            $"  name: {YamlPatcher.FormatScalar(request.Name, null)}",
        };

        if (!string.IsNullOrWhiteSpace(request.Description))
            lines.Add($"  description: {YamlPatcher.FormatScalar(request.Description, null)}");

        if (!string.IsNullOrWhiteSpace(request.Suffix))
            lines.Add($"  suffix: {YamlPatcher.FormatScalar(request.Suffix, null)}");

        if (copyTextures)
        {
            var components = _inheritance.ResolveComponents(request.Source);
            lines.Add("  components:");
            AddSpriteComponent("Sprite", "Sprite");
            AddSpriteComponent("Clothing", "Clothing");
            AddSpriteComponent("Item", "Item");

            void AddSpriteComponent(string componentType, string yamlType)
            {
                if (!components.ContainsKey(componentType))
                    return;

                lines.Add($"  - type: {yamlType}");
                lines.Add($"    sprite: {YamlPatcher.FormatScalar(newRsiPath!, null)}");
            }
        }

        return string.Join("\n", lines);
    }

    private static bool IsUnderPalmtreeRoot(string path, string root)
    {
        var relative = Path.GetRelativePath(root, path);
        var firstSegment = relative
            .Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();

        return string.Equals(firstSegment, "_PS", StringComparison.Ordinal);
    }

    private static bool IsValidId(string id)
    {
        return id.All(character => char.IsLetterOrDigit(character) || character is '_' or '-');
    }

    private static string EnsureTrailingNewline(string text)
    {
        return text.EndsWith('\n') ? text : text + "\n";
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.EnumerateFiles(source))
        {
            if (string.Equals(Path.GetFileName(file), ".DS_Store", StringComparison.OrdinalIgnoreCase))
                continue;

            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), overwrite: false);
        }

        foreach (var directory in Directory.EnumerateDirectories(source))
            CopyDirectory(directory, Path.Combine(destination, Path.GetFileName(directory)));
    }

    private static VariantResult Fail(string error) => new()
    {
        Ok = false,
        Error = error,
    };
}
