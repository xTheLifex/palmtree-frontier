using PrototypeStudio.Core.Prototypes;
using Xunit;

namespace PrototypeStudio.Tests;

public sealed class ManagedDeleteTests
{
    [Fact]
    public void DeletesOnlyTheManagedBlockFromASharedFile()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/delete.yml", """
            - type: entity
              id: ManualCoat
              name: manual coat

            # keep this note
            # prototype-studio: managed
            # prototype-studio-source: ManualCoat
            - type: entity
              id: ManagedCoat
              name: managed coat
            """);
        var original = File.ReadAllText(file);
        var backupDirectory = Path.Combine(workspace.Root, "backups");

        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new ManagedDeleteService(workspace.Info);
        var result = service.DeleteEntity(scan.ById["ManagedCoat"], backupDirectory);

        Assert.True(result.Ok, result.Error);
        Assert.False(result.FileDeleted);
        Assert.True(File.Exists(file));
        var text = File.ReadAllText(file);
        Assert.Contains("ManualCoat", text);
        Assert.DoesNotContain("ManagedCoat", text);
        Assert.DoesNotContain("prototype-studio:", text);
        Assert.Contains("# keep this note", text);
        Assert.NotNull(result.BackupPath);
        Assert.Equal(original, File.ReadAllText(result.BackupPath!));

        var rescanned = PrototypeScanner.Scan(workspace.Info);
        Assert.True(rescanned.ById.ContainsKey("ManualCoat"));
        Assert.False(rescanned.ById.ContainsKey("ManagedCoat"));
    }

    [Fact]
    public void DeletesTheFileWhenTheManagedBlockIsTheOnlyContent()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/only.yml", """
            # prototype-studio: managed
            # prototype-studio-source: Somewhere
            - type: entity
              id: OnlyManaged
              name: only managed
            """);
        var backupDirectory = Path.Combine(workspace.Root, "backups");

        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new ManagedDeleteService(workspace.Info);
        var result = service.DeleteEntity(scan.ById["OnlyManaged"], backupDirectory);

        Assert.True(result.Ok, result.Error);
        Assert.True(result.FileDeleted);
        Assert.False(File.Exists(file));
        Assert.NotNull(result.BackupPath);
        Assert.True(File.Exists(result.BackupPath));
    }

    [Fact]
    public void RefusesToDeleteUnmanagedContent()
    {
        using var workspace = new TestWorkspace();
        workspace.WritePrototype("_PS/manual.yml", """
            - type: entity
              id: ManualThing
              name: manual thing

            - type: marking
              id: ManualMarking
              bodyPart: Chest
              markingCategory: Chest
              sprites: []
            """);

        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new ManagedDeleteService(workspace.Info);

        var entity = service.DeleteEntity(scan.ById["ManualThing"], null);
        Assert.False(entity.Ok);
        Assert.Contains("managed", entity.Error, StringComparison.OrdinalIgnoreCase);

        var marking = service.DeleteMarking(scan.MarkingsById["ManualMarking"], null);
        Assert.False(marking.Ok);
        Assert.Contains("managed", marking.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void DeletesAManagedMarkingThroughTheMarkingService()
    {
        using var workspace = new TestWorkspace();
        var file = workspace.WritePrototype("_PS/managed-marking.yml", """
            - type: marking
              id: ManualMarking
              bodyPart: Chest
              markingCategory: Chest
              sprites: []

            # prototype-studio: managed
            # prototype-studio-source: ManualMarking
            - type: marking
              id: ManagedMarking
              bodyPart: Chest
              markingCategory: Chest
              sprites: []
            """);
        var backupDirectory = Path.Combine(workspace.Root, "backups");

        var scan = PrototypeScanner.Scan(workspace.Info);
        var service = new MarkingEditService(workspace.Info, scan);
        var result = service.Delete(scan.MarkingsById["ManagedMarking"], backupDirectory);

        Assert.True(result.Ok, result.Error);
        Assert.NotNull(result.BackupPath);
        Assert.True(File.Exists(file));
        var text = File.ReadAllText(file);
        Assert.Contains("ManualMarking", text);
        Assert.DoesNotContain("ManagedMarking", text);

        var rescanned = PrototypeScanner.Scan(workspace.Info);
        Assert.True(rescanned.MarkingsById.ContainsKey("ManualMarking"));
        Assert.False(rescanned.MarkingsById.ContainsKey("ManagedMarking"));
    }
}
