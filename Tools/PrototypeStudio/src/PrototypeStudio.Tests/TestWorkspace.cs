using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.Tests;

internal sealed class TestWorkspace : IDisposable
{
    public TestWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "prototype-studio-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(Root, "Resources", "Prototypes"));
        Directory.CreateDirectory(Path.Combine(Root, "Resources", "Textures"));
        Directory.CreateDirectory(Path.Combine(Root, "Content.Shared"));
        Directory.CreateDirectory(Path.Combine(Root, "RobustToolbox"));
        Info = new WorkspaceInfo(Root);
    }

    public string Root { get; }
    public WorkspaceInfo Info { get; }

    public string WritePrototype(string relativePath, string text)
    {
        var path = Path.Combine(Info.PrototypesPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
        return path;
    }

    public string WriteTextureFile(string relativePath, byte[] bytes)
    {
        var path = Path.Combine(Info.TexturesPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public string WriteRsi(string relativePath, string metaJson, params (string Name, byte[] Bytes)[] images)
    {
        var directory = Path.Combine(Info.TexturesPath, relativePath.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "meta.json"), metaJson);
        foreach (var (name, bytes) in images)
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), bytes);

        return directory;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch
        {
            // Best effort cleanup.
        }
    }
}
