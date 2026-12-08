namespace PrototypeStudio.Core.Workspace;

/// <summary>
/// A Space Station 14 checkout that Prototype Studio can read and edit.
/// </summary>
public sealed class WorkspaceInfo
{
    public WorkspaceInfo(string rootPath)
    {
        RootPath = Path.GetFullPath(rootPath);
    }

    public string RootPath { get; }

    public string Name => new DirectoryInfo(RootPath).Name;

    public string ResourcesPath => Path.Combine(RootPath, "Resources");

    public string PrototypesPath => Path.Combine(ResourcesPath, "Prototypes");

    public string TexturesPath => Path.Combine(ResourcesPath, "Textures");

    public string LinterPath => Path.Combine(RootPath, "bin", "Content.YAMLLinter", "Content.YAMLLinter.dll");

    public bool IsValid =>
        Directory.Exists(PrototypesPath) &&
        Directory.Exists(TexturesPath);

    public bool IsInsidePrototypes(string path) => IsInside(path, PrototypesPath);

    public bool IsInsideTextures(string path) => IsInside(path, TexturesPath);

    public string RelativePath(string path) => Path.GetRelativePath(RootPath, path);

    public static bool IsInside(string path, string root)
    {
        var fullPath = Path.GetFullPath(path);
        var fullRoot = Path.GetFullPath(root)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
            + Path.DirectorySeparatorChar;

        return fullPath.StartsWith(fullRoot, StringComparison.Ordinal);
    }
}

public static class WorkspaceLocator
{
    private static readonly string[] RequiredDirectories =
    {
        Path.Combine("Resources", "Prototypes"),
        Path.Combine("Resources", "Textures"),
        "Content.Shared",
        "RobustToolbox",
    };

    /// <summary>
    /// Walks up from <paramref name="startPath"/> until it finds an SS14 checkout.
    /// </summary>
    public static WorkspaceInfo? Find(string? startPath = null)
    {
        try
        {
            var current = ResolveStart(startPath);
            while (current != null)
            {
                if (LooksLikeWorkspace(current))
                    return new WorkspaceInfo(current);

                current = Directory.GetParent(current)?.FullName;
            }
        }
        catch
        {
            // Invalid paths are expected while the user is typing.
        }

        return null;
    }

    public static bool LooksLikeWorkspace(string path)
    {
        return RequiredDirectories.All(relative => Directory.Exists(Path.Combine(path, relative)));
    }

    private static string? ResolveStart(string? startPath)
    {
        if (string.IsNullOrWhiteSpace(startPath))
            startPath = Directory.GetCurrentDirectory();

        var fullPath = Path.GetFullPath(startPath);
        if (File.Exists(fullPath))
            fullPath = Path.GetDirectoryName(fullPath);

        return fullPath;
    }
}
