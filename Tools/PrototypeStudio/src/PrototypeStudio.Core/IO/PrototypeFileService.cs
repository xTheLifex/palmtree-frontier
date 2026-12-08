using System.Security.Cryptography;
using System.Text;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.Core.IO;

public sealed class TextFile
{
    public required string Path { get; init; }
    public required string Text { get; init; }
    public required bool HasBom { get; init; }
    public required string Hash { get; init; }
    public required string NewLine { get; init; }
}

public sealed class SaveResult
{
    public bool Ok { get; init; }
    public string? Error { get; init; }
    public string? BackupPath { get; init; }

    public static SaveResult Success(string? backupPath = null) => new()
    {
        Ok = true,
        BackupPath = backupPath,
    };

    public static SaveResult Fail(string error) => new()
    {
        Ok = false,
        Error = error,
    };
}

public sealed class PrototypeFileService
{
    private static readonly byte[] Utf8Bom = { 0xEF, 0xBB, 0xBF };

    public TextFile Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var hasBom = bytes.Length >= 3 &&
                     bytes[0] == Utf8Bom[0] &&
                     bytes[1] == Utf8Bom[1] &&
                     bytes[2] == Utf8Bom[2];

        var text = new UTF8Encoding(false).GetString(bytes, hasBom ? 3 : 0, bytes.Length - (hasBom ? 3 : 0));
        var newLine = text.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

        return new TextFile
        {
            Path = path,
            Text = text,
            HasBom = hasBom,
            Hash = Hash(bytes),
            NewLine = newLine,
        };
    }

    public SaveResult Save(
        WorkspaceInfo workspace,
        string path,
        string text,
        bool hasBom,
        string? expectedHash,
        string? backupDirectory)
    {
        if (!workspace.IsInsidePrototypes(path) && !workspace.IsInsideTextures(path))
            return SaveResult.Fail("Refusing to write outside Resources/Prototypes or Resources/Textures.");

        if (expectedHash != null)
        {
            if (!File.Exists(path))
                return SaveResult.Fail("The file disappeared after it was opened.");

            var currentHash = Hash(File.ReadAllBytes(path));
            if (!string.Equals(currentHash, expectedHash, StringComparison.OrdinalIgnoreCase))
                return SaveResult.Fail("The file changed on disk since it was opened. Reload it before saving.");
        }

        string? backupPath = null;
        if (backupDirectory != null && File.Exists(path))
        {
            var backup = new BackupService(backupDirectory);
            backupPath = backup.Backup(workspace, path);
        }

        try
        {
            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(directory))
                Directory.CreateDirectory(directory);

            var encoding = new UTF8Encoding(hasBom);
            var bytes = encoding.GetBytes(text);
            if (hasBom && (bytes.Length < 3 || bytes[0] != Utf8Bom[0] || bytes[1] != Utf8Bom[1] || bytes[2] != Utf8Bom[2]))
            {
                var withBom = new byte[bytes.Length + 3];
                Utf8Bom.CopyTo(withBom, 0);
                bytes.CopyTo(withBom, 3);
                bytes = withBom;
            }

            var temporary = path + ".prototype-studio.tmp";
            File.WriteAllBytes(temporary, bytes);

            if (!OperatingSystem.IsWindows() && File.Exists(path))
            {
                try
                {
                    File.SetUnixFileMode(temporary, File.GetUnixFileMode(path));
                }
                catch
                {
                    // Permissions are best-effort.
                }
            }

            File.Move(temporary, path, overwrite: true);
            return SaveResult.Success(backupPath);
        }
        catch (Exception ex)
        {
            return SaveResult.Fail("Could not write the file: " + ex.Message);
        }
    }

    public static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    public static string Hash(string text) => Hash(Encoding.UTF8.GetBytes(text));
}
