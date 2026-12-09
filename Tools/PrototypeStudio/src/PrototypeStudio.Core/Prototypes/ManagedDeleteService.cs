using PrototypeStudio.Core.IO;
using PrototypeStudio.Core.Workspace;

namespace PrototypeStudio.Core.Prototypes;

public sealed class DeleteResult
{
    public bool Ok { get; init; }
    public string? Error { get; init; }
    public string? BackupPath { get; init; }
    public bool FileDeleted { get; init; }
}

public sealed class ManagedDeleteService
{
    private readonly WorkspaceInfo _workspace;
    private readonly PrototypeFileService _files = new();

    public ManagedDeleteService(WorkspaceInfo workspace)
    {
        _workspace = workspace;
    }

    public DeleteResult DeleteEntity(PrototypeRecord record, string? backupDirectory)
    {
        return DeleteBlock(record.FilePath, record.DocumentIndex, record.EntityIndex, record.IsManaged, backupDirectory);
    }

    public DeleteResult DeleteMarking(MarkingRecord record, string? backupDirectory)
    {
        return DeleteBlock(record.FilePath, record.DocumentIndex, record.EntityIndex, record.IsManaged, backupDirectory);
    }

    private DeleteResult DeleteBlock(
        string path,
        int documentIndex,
        int entityIndex,
        bool isManaged,
        string? backupDirectory)
    {
        if (!isManaged)
            return Fail("Only prototypes and markings managed by Prototype Studio can be deleted.");

        if (!_workspace.IsInsidePrototypes(path))
            return Fail("Refusing to delete a file outside Resources/Prototypes.");

        if (!File.Exists(path))
            return Fail("The prototype file no longer exists.");

        var file = _files.Read(path);
        var document = YamlSpanDocument.Parse(file.Text);
        var entity = document.GetEntity(documentIndex, entityIndex);
        if (entity == null)
            return Fail("Could not locate the managed block in its YAML file.");

        var lines = file.Text.Split('\n');
        var startLine = (int)entity.Start.Line;
        var lastLine = entity.Entries.Count > 0
            ? entity.Entries.Max(entry => entry.Value.End.Line)
            : entity.Start.Line;

        var markerStart = startLine;
        var commentStart = startLine - 2;
        while (commentStart >= 0)
        {
            var line = lines[commentStart].Trim();
            if (line.Length == 0 || !line.StartsWith("#", StringComparison.Ordinal))
                break;

            if (string.Equals(line, "# prototype-studio: managed", StringComparison.OrdinalIgnoreCase))
            {
                markerStart = commentStart + 1;
                break;
            }

            commentStart--;
        }

        var totalBlocks = document.Documents.Sum(entry =>
            entry.Kind == YamlSpanKind.Sequence ? entry.Items.Count : 1);

        if (totalBlocks <= 1)
        {
            string? backupPath = null;
            if (!string.IsNullOrWhiteSpace(backupDirectory))
            {
                try
                {
                    backupPath = new BackupService(backupDirectory).Backup(_workspace, path);
                }
                catch (Exception ex)
                {
                    return Fail("Could not create a backup: " + ex.Message);
                }
            }

            try
            {
                File.Delete(path);
                return new DeleteResult { Ok = true, BackupPath = backupPath, FileDeleted = true };
            }
            catch (Exception ex)
            {
                return Fail("Could not delete the file: " + ex.Message);
            }
        }

        var start = document.LineStart(markerStart);
        var end = document.LineEnd(lastLine);
        if (end < file.Text.Length && file.Text[end] == '\n')
            end++;

        var newText = file.Text.Remove(start, end - start);
        if (!PrototypeEditService.ValidateYaml(newText, out var error))
            return Fail("Deleting the block would leave invalid YAML: " + error);

        var save = _files.Save(_workspace, path, newText, file.HasBom, file.Hash, backupDirectory);
        return save.Ok
            ? new DeleteResult { Ok = true, BackupPath = save.BackupPath }
            : Fail(save.Error ?? "Could not save the file after deleting the block.");
    }

    private static DeleteResult Fail(string error) => new()
    {
        Ok = false,
        Error = error,
    };
}
