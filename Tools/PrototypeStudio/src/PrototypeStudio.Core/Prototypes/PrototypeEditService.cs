using PrototypeStudio.Core.IO;
using PrototypeStudio.Core.Workspace;
using YamlDotNet.RepresentationModel;

namespace PrototypeStudio.Core.Prototypes;

public sealed class EditResult
{
    public bool Ok { get; init; }
    public string? Error { get; init; }
    public string? Text { get; init; }
    public string? BackupPath { get; init; }

    public static EditResult Success(string text, string? backupPath) => new()
    {
        Ok = true,
        Text = text,
        BackupPath = backupPath,
    };

    public static EditResult Fail(string error) => new()
    {
        Ok = false,
        Error = error,
    };
}

public sealed class PrototypeEditService
{
    private readonly WorkspaceInfo _workspace;
    private readonly PrototypeFileService _files = new();

    public PrototypeEditService(WorkspaceInfo workspace)
    {
        _workspace = workspace;
    }

    public EditResult EditTopLevel(
        PrototypeRecord record,
        string? name,
        string? description,
        string? suffix,
        string? backupDirectory)
    {
        var file = _files.Read(record.FilePath);
        var text = file.Text;
        var newLine = file.NewLine;

        foreach (var (field, value) in new[]
                 {
                     ("name", name),
                     ("description", description),
                     ("suffix", suffix),
                 })
        {
            var patch = YamlPatcher.SetTopLevelScalar(
                text,
                record.DocumentIndex,
                record.EntityIndex,
                field,
                string.IsNullOrWhiteSpace(value) ? null : value,
                newLine);

            if (!patch.Changed)
                return EditResult.Fail(patch.Error ?? "The YAML could not be updated.");

            text = patch.Text!;
        }

        if (string.Equals(text, file.Text, StringComparison.Ordinal))
            return EditResult.Success(text, null);

        if (!ValidateYaml(text, out var error))
            return EditResult.Fail(error);

        var save = _files.Save(_workspace, record.FilePath, text, file.HasBom, file.Hash, backupDirectory);
        return save.Ok
            ? EditResult.Success(text, save.BackupPath)
            : EditResult.Fail(save.Error ?? "Could not save the prototype.");
    }

    public EditResult SetComponentScalar(
        PrototypeRecord record,
        string componentType,
        string field,
        string? value,
        bool createMissingComponent,
        string? backupDirectory)
    {
        var file = _files.Read(record.FilePath);
        var patch = YamlPatcher.SetComponentScalar(
            file.Text,
            record.DocumentIndex,
            record.EntityIndex,
            componentType,
            field,
            string.IsNullOrWhiteSpace(value) ? null : value,
            file.NewLine,
            createMissingComponent);

        if (!patch.Changed)
            return EditResult.Fail(patch.Error ?? "The YAML could not be updated.");

        if (!ValidateYaml(patch.Text!, out var error))
            return EditResult.Fail(error);

        var save = _files.Save(_workspace, record.FilePath, patch.Text!, file.HasBom, file.Hash, backupDirectory);
        return save.Ok
            ? EditResult.Success(patch.Text!, save.BackupPath)
            : EditResult.Fail(save.Error ?? "Could not save the prototype.");
    }

    public EditResult EditComponentFields(
        PrototypeRecord record,
        IReadOnlyList<ComponentScalarEdit> edits,
        string? backupDirectory)
    {
        var file = _files.Read(record.FilePath);
        var text = file.Text;

        foreach (var edit in edits)
        {
            var patch = edit.Values != null
                ? YamlPatcher.SetComponentSequence(
                    text,
                    record.DocumentIndex,
                    record.EntityIndex,
                    edit.ComponentType,
                    edit.Field,
                    edit.Values,
                    file.NewLine,
                    edit.CreateMissingComponent)
                : YamlPatcher.SetComponentScalar(
                    text,
                    record.DocumentIndex,
                    record.EntityIndex,
                    edit.ComponentType,
                    edit.Field,
                    string.IsNullOrWhiteSpace(edit.Value) ? null : edit.Value,
                    file.NewLine,
                    edit.CreateMissingComponent);

            if (!patch.Changed)
                return EditResult.Fail(patch.Error ?? $"Could not update {edit.ComponentType}.{edit.Field}.");

            text = patch.Text!;
        }

        if (string.Equals(text, file.Text, StringComparison.Ordinal))
            return EditResult.Success(text, null);

        if (!ValidateYaml(text, out var error))
            return EditResult.Fail(error);

        var save = _files.Save(_workspace, record.FilePath, text, file.HasBom, file.Hash, backupDirectory);
        return save.Ok
            ? EditResult.Success(text, save.BackupPath)
            : EditResult.Fail(save.Error ?? "Could not save the prototype.");
    }

    public EditResult SaveYaml(PrototypeRecord record, string text, string? backupDirectory)
    {
        if (!ValidateYaml(text, out var error))
            return EditResult.Fail(error);

        var file = _files.Read(record.FilePath);
        var save = _files.Save(_workspace, record.FilePath, text, file.HasBom, file.Hash, backupDirectory);
        return save.Ok
            ? EditResult.Success(text, save.BackupPath)
            : EditResult.Fail(save.Error ?? "Could not save the YAML.");
    }

    public static bool ValidateYaml(string text, out string error)
    {
        try
        {
            var stream = new YamlStream();
            stream.Load(new StringReader(text));
            error = string.Empty;
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }
}
