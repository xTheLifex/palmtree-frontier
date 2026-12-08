using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.Core.IO;

public sealed class BackupService
{
    public BackupService(string backupRoot)
    {
        BackupRoot = backupRoot;
    }

    public string BackupRoot { get; }

    public string Backup(WorkspaceInfo workspace, string filePath)
    {
        var relative = workspace.RelativePath(filePath);
        var timestamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
        var destination = Path.Combine(
            BackupRoot,
            Sanitize(workspace.Name),
            timestamp,
            relative.Replace('/', Path.DirectorySeparatorChar));

        var directory = Path.GetDirectoryName(destination);
        if (!string.IsNullOrWhiteSpace(directory))
            Directory.CreateDirectory(directory);

        File.Copy(filePath, destination, overwrite: true);
        return destination;
    }

    private static string Sanitize(string value)
    {
        foreach (var invalid in Path.GetInvalidFileNameChars())
            value = value.Replace(invalid, '_');

        return value;
    }
}
